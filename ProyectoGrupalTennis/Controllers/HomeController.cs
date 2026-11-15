using AcademiaTennisDAL.Context;
using AcademiaTennisDAL.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProyectoGrupalTennis.Models;
using ProyectoGrupalTennis.Services;
using System.Diagnostics;

namespace ProyectoGrupalTennis.Controllers
{
    public class HomeController : Controller
    {
        private readonly AppDbContext _context;
        private readonly GoogleCalendarService _calendarService;

        public HomeController(AppDbContext context, GoogleCalendarService calendarService)
        {
            _context = context;
            _calendarService = calendarService;
        }

        #region Vistas generales

        public IActionResult Index() => View();

        public IActionResult Privacy() => View();

        // Módulo desactivado
        //public IActionResult Retencion() => View();

        public IActionResult Campeonatos() =>
            View("~/Views/Campeonatos/campeonatos.cshtml");

        public IActionResult Tienda() =>
            View("~/Views/Home/Tienda.cshtml");

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error() =>
            View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });

        #endregion

        #region Dashboard

        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> Dashboard(DateTime? fechaInicio, DateTime? fechaFin)
        {
            var model = await ConstruirDashboardAdminAsync(fechaInicio, fechaFin);
            return View("~/Views/Dashboard/Index.cshtml", model);
        }

        [Authorize(Roles = "Administrador")]
        [HttpGet]
        public async Task<IActionResult> FiltrarDashboardAdmin(DateTime? fechaInicio, DateTime? fechaFin)
        {
            var model = await ConstruirDashboardAdminAsync(fechaInicio, fechaFin);
            return PartialView("~/Views/Dashboard/_DashboardAdmin.cshtml", model);
        }


        [Authorize(Roles = "Administrador")]
        [HttpGet]
        public async Task<IActionResult> FiltrarDashboardProfesor(int idProfesor)
        {
            var profesorExiste = await _context.Profesores
                .AnyAsync(p => p.Id == idProfesor);

            if (!profesorExiste)
                return NotFound();

            var model = await ConstruirDashboardProfesorAsync(idProfesor);

            return PartialView(
                "~/Views/Dashboard/_DashboardProfesorDashboard.cshtml",
                model);
        }


        private async Task<DashboardAdminViewModel> ConstruirDashboardAdminAsync(DateTime? fechaInicio, DateTime? fechaFin)
        {
            var inicio = (fechaInicio ?? new DateTime(DateTime.Now.Year, DateTime.Now.Month, 1)).Date;
            var fin = (fechaFin ?? inicio.AddMonths(1).AddDays(-1)).Date;

            var alumnosActivos = await _context.Matriculas
                .Where(m => m.Estado == "Activa")
                .Select(m => m.IdAlumno)
                .Distinct()
                .CountAsync();

            var alumnosNuevosEnPeriodo = await _context.Matriculas
                .Where(m => m.Estado == "Activa"
                         && m.FechaMatricula.Date >= inicio
                         && m.FechaMatricula.Date <= fin)
                .Select(m => m.IdAlumno)
                .Distinct()
                .CountAsync();

            var clasesDelPeriodo = await _context.ClasesProgramadas
                .Include(c => c.Curso)
                    .ThenInclude(c => c.Profesor)
                .Where(c => c.FechaClase.Date >= inicio && c.FechaClase.Date <= fin)
                .OrderBy(c => c.FechaClase)
                .ToListAsync();

            var profesoresActivos = await _context.Profesores
                .Where(p => p.Activo)
                .CountAsync();

            var cursosMasDemandados = await _context.Matriculas
                .Where(m => m.FechaMatricula.Date >= inicio && m.FechaMatricula.Date <= fin)
                .GroupBy(m => m.Curso.Nombre)
                .Select(g => new CursoDemandaViewModel
                {
                    NombreCurso = g.Key,
                    TotalMatriculas = g.Count()
                })
                .OrderByDescending(c => c.TotalMatriculas)
                .Take(3)
                .ToListAsync();

            var ingresosPeriodo = await _context.Pagos
                .Where(p => p.Estado == "Pagado"
                         && p.FechaPago.Date >= inicio
                         && p.FechaPago.Date <= fin)
                .SumAsync(p => (decimal?)p.Monto) ?? 0;

            var model = new DashboardAdminViewModel
            {
                FechaInicio = inicio,
                FechaFin = fin,
                AlumnosActivos = alumnosActivos,
                AlumnosNuevosEnPeriodo = alumnosNuevosEnPeriodo,
                ClasesProgramadas = clasesDelPeriodo.Count,
                ProfesoresActivos = profesoresActivos,
                IngresosPeriodo = ingresosPeriodo,
                CursosMasDemandados = cursosMasDemandados,
                ClasesDelPeriodo = clasesDelPeriodo.Select(c => new ClaseResumenViewModel
                {
                    NombreCurso = c.Curso?.Nombre ?? "Sin curso",
                    Profesor = c.Curso?.Profesor != null
                        ? $"{c.Curso.Profesor.Nombre} {c.Curso.Profesor.Apellidos}"
                        : "Sin asignar",
                    Fecha = c.FechaClase,
                    HoraInicio = c.HoraInicio,
                    CuposOcupados = c.Curso?.Matriculas?.Count(m => m.Estado == "Activa") ?? 0,
                    CuposTotales = c.Curso?.CuposDisponibles ?? 0,
                    Estado = c.Estado
                }).ToList(),
                Alertas = new List<string>()
            };

            var clasesLlenas = model.ClasesDelPeriodo.Count(c => c.CuposOcupados >= c.CuposTotales && c.CuposTotales > 0);
            if (clasesLlenas > 0)
                model.Alertas.Add($"{clasesLlenas} clase(s) alcanzaron el límite de cupos.");

            if (alumnosNuevosEnPeriodo > 0)
                model.Alertas.Add($"{alumnosNuevosEnPeriodo} alumno(s) nuevo(s) se matricularon en este periodo.");

            return model;
        }


        private async Task<List<Profesor>> ObtenerProfesoresDashboardAsync()
        {
            return await _context.Profesores
                .AsNoTracking()
                .Where(p => p.Activo)
                .OrderBy(p => p.Nombre)
                .ThenBy(p => p.Apellidos)
                .ToListAsync();
        }


        private async Task<List<ApplicationUser>> ObtenerAlumnosDashboardAsync()
        {
            return await _context.Users
                .AsNoTracking()
                .Where(u => _context.Matriculas
                    .Any(m => m.IdAlumno == u.Id))
                .OrderBy(u => u.Nombre)
                .ThenBy(u => u.Apellido)
                .ToListAsync();
        }


        private async Task<DashboardAlumnoViewModel> ConstruirDashboardAlumnoAsync(string idAlumno)
        {
            var alumno = await _context.Users
                .AsNoTracking()
                .FirstOrDefaultAsync(u => u.Id == idAlumno);

            var model = new DashboardAlumnoViewModel
            {
                IdAlumnoSeleccionado = idAlumno,
                NombreAlumno = alumno != null
                    ? $"{alumno.Nombre} {alumno.Apellido}"
                    : "Alumno no encontrado"
            };

            if (alumno == null)
                return model;

            var matriculas = await _context.Matriculas
                .AsNoTracking()
                .Include(m => m.Curso)
                    .ThenInclude(c => c.Profesor)
                .Where(m => m.IdAlumno == idAlumno)
                .ToListAsync();

            model.CursosMatriculados = matriculas
                .Select(m => m.IdCurso)
                .Distinct()
                .Count();

            var idsCursos = matriculas
                .Where(m => m.Estado == "Activa")
                .Select(m => m.IdCurso)
                .Distinct()
                .ToList();

            var horarios = await _context.Horarios
                .AsNoTracking()
                .Where(h => idsCursos.Contains(h.IdCurso))
                .ToListAsync();

            var ahora = DateTime.Now;

            model.ClasesProgramadas = horarios.Count(h =>
                h.Fecha.Date.Add(h.HoraInicio) > ahora);

            model.ClasesFinalizadas = horarios.Count(h =>
                h.Fecha.Date.Add(h.HoraFin) <= ahora);

            var evaluaciones = await _context.ProgresosAlumno
                .AsNoTracking()
                .Where(p => p.IdAlumno == idAlumno)
                .ToListAsync();

            model.TotalEvaluaciones = evaluaciones.Count;

            model.NivelTecnicoPromedio = evaluaciones.Any()
                ? Math.Round(evaluaciones.Average(p => p.Promedio), 1)
                : 0;

            model.Cursos = matriculas
                .Select(m => new CursoAlumnoResumenViewModel
                {
                    NombreCurso = m.Curso.Nombre,
                    NombreProfesor = m.Curso.Profesor != null
                        ? $"{m.Curso.Profesor.Nombre} {m.Curso.Profesor.Apellidos}"
                        : "Sin profesor",
                    Estado = m.Estado
                })
                .ToList();

            return model;
        }


        [Authorize(Roles = "Administrador")]
        [HttpGet]
        public async Task<IActionResult> CargarDashboardAlumno()
        {
            var model = new DashboardAlumnoViewModel();

            model.Alumnos = (await ObtenerAlumnosDashboardAsync())
                .Select(a => new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem
                {
                    Value = a.Id,
                    Text = $"{a.Nombre} {a.Apellido}"
                })
                .ToList();

            return PartialView(
                "~/Views/Dashboard/_DashboardUsuarioDashboard.cshtml",
                model);
        }

        [Authorize(Roles = "Administrador")]
        [HttpGet]
        public async Task<IActionResult> FiltrarDashboardAlumno(string idAlumno)
        {
            if (string.IsNullOrWhiteSpace(idAlumno))
                return BadRequest();

            var alumnoExiste = await _context.Matriculas
                .AnyAsync(m => m.IdAlumno == idAlumno);

            if (!alumnoExiste)
                return NotFound();

            var model = await ConstruirDashboardAlumnoAsync(idAlumno);

            model.Alumnos = (await ObtenerAlumnosDashboardAsync())
                .Select(a => new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem
                {
                    Value = a.Id,
                    Text = $"{a.Nombre} {a.Apellido}"
                })
                .ToList();

            return PartialView(
                "~/Views/Dashboard/_DashboardUsuarioDashboard.cshtml",
                model);
        }




        private async Task<DashboardProfesorViewModel> ConstruirDashboardProfesorAsync(int idProfesor)
        {
            var profesor = await _context.Profesores
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.Id == idProfesor);

            var model = new DashboardProfesorViewModel
            {
                IdProfesorSeleccionado = idProfesor,
                NombreProfesor = profesor != null
                    ? $"{profesor.Nombre} {profesor.Apellidos}"
                    : "Profesor no encontrado"
            };

            model.Profesores = (await ObtenerProfesoresDashboardAsync())
    .Select(p => new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem
    {
        Value = p.Id.ToString(),
        Text = $"{p.Nombre} {p.Apellidos}"
    })
    .ToList();

            if (profesor == null)
                return model;


            // Contar las evaluaciones técnicas realizadas por el profesor
            model.TotalEvaluaciones = await _context.ProgresosAlumno
                .AsNoTracking()
                .CountAsync(p => p.IdProfesor == profesor.UserId);


            var cursos = await _context.Cursos
                .AsNoTracking()
                .Where(c => c.IdProfesor == idProfesor)
                .Select(c => new
                {
                    c.IdCurso,
                    c.Nombre,
                    c.Activo
                })
                .ToListAsync();

            var idsCursos = cursos
                .Select(c => c.IdCurso)
                .ToList();

            model.CursosAsignados = cursos.Count;

            model.AlumnosActivos = await _context.Matriculas
                .AsNoTracking()
                .Where(m => idsCursos.Contains(m.IdCurso)
                         && m.Estado == "Activa")
                .Select(m => m.IdAlumno)
                .Distinct()
                .CountAsync();


            var horariosProfesor = await _context.Horarios
                .AsNoTracking()
                .Where(h => idsCursos.Contains(h.IdCurso))
                .ToListAsync();

            model.ClasesImpartidas = horariosProfesor.Count(h =>
                h.Fecha.Date.Add(h.HoraFin) <= DateTime.Now);


            model.Cursos = await _context.Cursos
                .AsNoTracking()
                .Where(c => c.IdProfesor == idProfesor)
                .Select(c => new CursoProfesorResumenViewModel
                {
                    NombreCurso = c.Nombre,
                    AlumnosMatriculados = c.Matriculas
                        .Count(m => m.Estado == "Activa"),
                    Estado = c.Activo ? "Activo" : "Inactivo"
                })
                .ToListAsync();

            return model;
        }


        [Authorize(Roles = "Administrador")]
        [HttpGet]
        public async Task<IActionResult> CargarDashboardProfesor()
        {
            var model = new DashboardProfesorViewModel();

            model.Profesores = (await ObtenerProfesoresDashboardAsync())
                .Select(p => new Microsoft.AspNetCore.Mvc.Rendering.SelectListItem
                {
                    Value = p.Id.ToString(),
                    Text = $"{p.Nombre} {p.Apellidos}"
                })
                .ToList();

            return PartialView(
                "~/Views/Dashboard/_DashboardProfesorDashboard.cshtml",
                model);
        }


        [Authorize(Roles = "Usuario")]
        [HttpGet]
        public async Task<IActionResult> MiDashboardAlumno()
        {
            var idAlumno = User.FindFirst(
                System.Security.Claims.ClaimTypes.NameIdentifier
            )?.Value;

            if (string.IsNullOrEmpty(idAlumno))
                return Unauthorized();

            var model = await ConstruirDashboardAlumnoAsync(idAlumno);

            return View(
                "~/Views/Dashboard/MiDashboardAlumno.cshtml",
                model
            );
        }


        [Authorize(Roles = "Profesor")]
        [HttpGet]
        public async Task<IActionResult> MiDashboardProfesor()
        {
            var userId = User.FindFirst(
                System.Security.Claims.ClaimTypes.NameIdentifier
            )?.Value;

            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            var profesor = await _context.Profesores
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.UserId == userId);

            if (profesor == null)
                return NotFound("No se encontró el perfil del profesor.");

            var model = await ConstruirDashboardProfesorAsync(profesor.Id);

            return View(
                "~/Views/Dashboard/MiDashboardProfesor.cshtml",
                model
            );
        }


        #endregion

        #region Notificaciones

        public IActionResult Notificaciones() =>
            View("~/Views/Notificaciones/Index.cshtml");

        #endregion

        #region Feedback

        public IActionResult Feedback() =>
            View("~/Views/Feedback/Index.cshtml");

        #endregion

        #region Progreso

        public IActionResult Progreso() =>
            View("~/Views/Progreso/Index.cshtml");

        #endregion

        #region Seguridad y autenticación

        public IActionResult Login() =>
            View("~/Views/Auth/Login.cshtml");

        public IActionResult Registro() =>
            RedirectToAction("Registro", "Auth");

        public IActionResult RecuperarContrasena() =>
            View("~/Views/Auth/RecuperarContrasena.cshtml");

        #endregion

        #region Perfiles

        [Authorize(Roles = "Administrador")]
        public IActionResult PerfilAdmin() =>
            View("~/Views/Perfiles/PerfilAdmin.cshtml");

        [Authorize(Roles = "Administrador")]
        public IActionResult AdminCursos() =>
            RedirectToAction("Index", "Curso");

        [Authorize(Roles = "Administrador")]
        public IActionResult AdminAlumnos() =>
            RedirectToAction("Index", "Alumnos");

        [Authorize(Roles = "Administrador")]
        public IActionResult AdminProfesores() =>
            View("~/Views/Perfiles/AdminProfesores.cshtml");

        [Authorize(Roles = "Administrador")]
        public IActionResult AdminFacturacion() =>
            View("~/Views/Perfiles/AdminFacturacion.cshtml");


        [Authorize(Roles = "Administrador")]
        public IActionResult AdminFacturas() =>
            View("~/Views/Perfiles/AdminFacturas.cshtml");

        [Authorize(Roles = "Administrador")]
        public IActionResult AdminUsuario() =>
            View("~/Views/Perfiles/AdminUsuario.cshtml");

        #endregion

        #region Perfil Usuario

        [Authorize(Roles = "Usuario")]
        public IActionResult PerfilUsuario() =>
            View("~/Views/Perfiles/PerfilUsuario.cshtml");

        [Authorize(Roles = "Usuario")]
        public IActionResult UsuarioPagos() =>
            RedirectToAction("HistorialPagos", "Usuario");

        [Authorize(Roles = "Usuario")]
        public IActionResult UsuarioHistorialPagos() =>
            View("~/Views/Perfiles/UsuarioHistorialPagos.cshtml");

        #endregion

        #region Perfil Profesor

        [Authorize(Roles = "Profesor")]
        public async Task<IActionResult> PerfilProfesor()
        {
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            ViewBag.TieneGoogleCalendar = userId != null
                && await _calendarService.TieneTokenAsync(userId);
            return View("~/Views/Perfiles/PerfilProfesor.cshtml");
        }

        [Authorize(Roles = "Profesor")]
        public IActionResult ProfesorAlumnos() =>
            View("~/Views/Perfiles/ProfesorAlumnos.cshtml");

        [Authorize(Roles = "Profesor")]
        public IActionResult ProfesorCursos() =>
            RedirectToAction("MisCursos", "PerfilProfesor");

        #endregion

        #region Gamificacion

        // Módulo desactivado a pedido del cliente (USER-DESACTIVAR-01)
        //public IActionResult Gamificacion() =>
        //    View("~/Views/Gamificacion/Index.cshtml");

        #endregion

        #region Geolocalizacion

        public IActionResult Geolocalizacion() =>
            View("~/Views/Geolocalizacion/Index.cshtml");

        #endregion

        #region Matricula

        public IActionResult Matricula() =>
            View("~/Views/Matricula/Index.cshtml");

        #endregion
    }
}