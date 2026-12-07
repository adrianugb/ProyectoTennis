using AcademiaTennisBLL.Services;
using AcademiaTennisDAL.Context;
using AcademiaTennisDAL.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ProyectoGrupalTennis.Helpers;
using ProyectoGrupalTennis.Models;
using ProyectoGrupalTennis.Services;

namespace ProyectoGrupalTennis.Controllers
{
    [Authorize(Roles = "Administrador")]
    public class CursoController : Controller
    {
        private readonly ICursoService _service;
        private readonly AppDbContext _context;
        private readonly EmailService _emailService;
        private readonly GoogleCalendarService _calendarService;
        private readonly UserManager<ApplicationUser> _userManager;

        public CursoController(
        ICursoService service,
        AppDbContext context,
        EmailService emailService,
        GoogleCalendarService calendarService,
        UserManager<ApplicationUser> userManager)
        {
            _service = service;
            _context = context;
            _emailService = emailService;
            _calendarService = calendarService;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index(
            string? buscar,
            string? nivel,
            string? estado)
        {

            await _service.ActualizarCursosFinalizadosAsync();

            var cursos = _service.ObtenerTodos();

            var ahora = DateTime.Now;

            var idsCursosVigentes = await _context.Horarios
                .AsNoTracking()
                .ToListAsync();

            var idsVigentes = idsCursosVigentes
                .Where(h => h.Fecha.Date.Add(h.HoraFin) > ahora)
                .Select(h => h.IdCurso)
                .Distinct()
                .ToHashSet();

            cursos = cursos
                .Where(c =>
                    idsVigentes.Contains(c.IdCurso) ||
                    !idsCursosVigentes.Any(h => h.IdCurso == c.IdCurso))
                .ToList();


            if (!string.IsNullOrWhiteSpace(buscar))
            {
                cursos = cursos
                    .Where(c => c.Nombre.Contains(
                        buscar,
                        StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }

            if (!string.IsNullOrWhiteSpace(nivel))
            {
                cursos = cursos
                    .Where(c => c.Nivel == nivel)
                    .ToList();
            }

            if (estado == "Activo")
            {
                cursos = cursos
                    .Where(c => c.Activo)
                    .ToList();
            }
            else if (estado == "Inactivo")
            {
                cursos = cursos
                    .Where(c => !c.Activo)
                    .ToList();
            }

            return View(
                "~/Views/Cursos/Index.cshtml",
                cursos);
        }

        public async Task<IActionResult> Agregar()
        {
            var vm = new CursoFormViewModel
            {
                Curso = new Curso(),

                Profesores =
                    await ObtenerProfesoresConRolAsync(),

                Horarios = new List<HorarioInputViewModel>
        {
            new HorarioInputViewModel()
        }
            };

            return View("~/Views/Cursos/Agregar.cshtml", vm);
        }

        // POST: /Curso/Agregar
        [HttpPost]
        public async Task<IActionResult> Agregar(CursoFormViewModel vm)
        {
            if (!ModelState.IsValid)
            {
                vm.Profesores =
                    await ObtenerProfesoresConRolAsync();
                return View("~/Views/Cursos/Agregar.cshtml", vm);
            }

            try
            {
                var horarios = MapearHorarios(vm.Horarios);
                _service.Agregar(vm.Curso, horarios);

                // ── Google Calendar: crear evento en el calendario del admin ──
                var adminUserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (adminUserId != null && await _calendarService.TieneTokenAsync(adminUserId))
                {
                    try
                    {
                        foreach (var h in horarios)
                        {
                            var eventId = await _calendarService.CrearEventoAsync(
                                adminUserId,
                                $"Clase: {vm.Curso.Nombre}",
                                $"Nivel: {vm.Curso.Nivel}",
                                h.Fecha, h.HoraInicio, h.HoraFin);

                            if (eventId != null)
                            {
                                h.GoogleEventId = eventId;
                                await _context.SaveChangesAsync();
                            }
                        }
                    }
                    catch
                    {
                        await _calendarService.EliminarTokenAsync(adminUserId);
                        TempData["MensajeAviso"] = "Curso creado. La conexión con Google Calendar expiró, volvé a autorizarla desde tu perfil.";
                    }
                }

                // ── Google Calendar: crear evento en el calendario del profesor asignado ──
                if (vm.Curso.IdProfesor.HasValue)
                {
                    var profesor = await _context.Profesores
                        .FirstOrDefaultAsync(p => p.Id == vm.Curso.IdProfesor.Value);

                    if (profesor?.UserId != null && await _calendarService.TieneTokenAsync(profesor.UserId))
                    {
                        try
                        {
                            foreach (var h in horarios)
                            {
                                await _calendarService.CrearEventoAsync(
                                    profesor.UserId,
                                    $"Clase a impartir: {vm.Curso.Nombre}",
                                    $"Nivel: {vm.Curso.Nivel}",
                                    h.Fecha, h.HoraInicio, h.HoraFin);
                            }
                        }
                        catch
                        {
                            await _calendarService.EliminarTokenAsync(profesor.UserId);
                        }
                    }
                }

                return RedirectToAction("Index", "Curso");
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", ex.Message);
                vm.Profesores =
                    await ObtenerProfesoresConRolAsync();
                return View("~/Views/Cursos/Agregar.cshtml", vm);
            }
        }

        public async Task<IActionResult> Editar(int id)
        {
            var curso = _service.ObtenerPorId(id);

            if (curso == null)
            {
                return NotFound();
            }

            var vm = new CursoFormViewModel
            {
                Curso = curso,

                Profesores =
                    await ObtenerProfesoresConRolAsync(),

                Horarios = curso.Horarios
                    .Select(h => new HorarioInputViewModel
                    {
                        IdHorario = h.IdHorario,

                        Fecha = h.Fecha != DateTime.MinValue
                            ? h.Fecha.ToString("yyyy-MM-dd")
                            : string.Empty,

                        HoraInicio =
                            $"{h.HoraInicio.Hours:D2}:{h.HoraInicio.Minutes:D2}",

                        HoraFin =
                            $"{h.HoraFin.Hours:D2}:{h.HoraFin.Minutes:D2}"
                    })
                    .ToList()
            };

            if (vm.Horarios.Count == 0)
            {
                vm.Horarios.Add(
                    new HorarioInputViewModel());
            }

            return View("~/Views/Cursos/Editar.cshtml", vm);
        }

        // POST: /Curso/Editar
        [HttpPost]
        public async Task<IActionResult> Editar(CursoFormViewModel vm)
        {
            if (!ModelState.IsValid)
            {
                vm.Profesores =
                    await ObtenerProfesoresConRolAsync();
                return View("~/Views/Cursos/Editar.cshtml", vm);
            }

            try
            {
                // Guardar GoogleEventIds existentes antes de que Actualizar los reemplace
                var horariosAnteriores = await _context.Horarios
                    .Where(h => h.IdCurso == vm.Curso.IdCurso)
                    .ToListAsync();

                var horarios = MapearHorarios(vm.Horarios);
                _service.Actualizar(vm.Curso, horarios);

                // ── Google Calendar: actualizar eventos del admin ──
                var adminUserId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (adminUserId != null && await _calendarService.TieneTokenAsync(adminUserId))
                {
                    // Eliminar eventos anteriores
                    foreach (var hAnterior in horariosAnteriores.Where(h => h.GoogleEventId != null))
                    {
                        await _calendarService.EliminarEventoAsync(adminUserId, hAnterior.GoogleEventId!);
                    }

                    // Crear nuevos eventos
                    var horariosNuevos = await _context.Horarios
                        .Where(h => h.IdCurso == vm.Curso.IdCurso)
                        .ToListAsync();

                    foreach (var h in horariosNuevos)
                    {
                        var eventId = await _calendarService.CrearEventoAsync(
                            adminUserId,
                            $"Clase: {vm.Curso.Nombre}",
                            $"Nivel: {vm.Curso.Nivel}",
                            h.Fecha, h.HoraInicio, h.HoraFin);

                        if (eventId != null)
                        {
                            h.GoogleEventId = eventId;
                        }
                    }
                    await _context.SaveChangesAsync();
                }

                return RedirectToAction("Index", "Curso");
            }
            catch (Exception ex)
            {
                ModelState.AddModelError("", ex.Message);
                vm.Profesores =
                    await ObtenerProfesoresConRolAsync();
                return View("~/Views/Cursos/Editar.cshtml", vm);
            }
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> Eliminar(int id)
        {
            var curso = await _context.Cursos
                .Include(c => c.Matriculas)
                .Include(c => c.Horarios)
                .FirstOrDefaultAsync(c =>
                    c.IdCurso == id);

            if (curso == null)
            {
                TempData["MensajeError"] =
                    "No se encontró el curso seleccionado.";

                return RedirectToAction(nameof(Index));
            }

            bool tieneMatriculas =
                curso.Matriculas != null &&
                curso.Matriculas.Any();

            bool tienePagos = await _context.Pagos
                .AnyAsync(p =>
                    p.IdCurso == id ||
                    (
                        p.Matricula != null &&
                        p.Matricula.IdCurso == id
                    ));

            if (tieneMatriculas || tienePagos)
            {
                TempData["MensajeError"] =
                    "El curso no puede eliminarse porque tiene matrículas " +
                    "o pagos relacionados. Puede desactivarlo para conservar " +
                    "el historial.";

                return RedirectToAction(nameof(Index));
            }

            if (curso.Horarios != null &&
                curso.Horarios.Any())
            {
                _context.Horarios.RemoveRange(
                    curso.Horarios);
            }

            _context.Cursos.Remove(curso);

            await _context.SaveChangesAsync();

            TempData["MensajeExito"] =
                "El curso fue eliminado correctamente.";

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [Authorize(Roles = "Administrador")]
        public async Task<IActionResult> CambiarEstado(int id, bool activo)
        {
            var curso = await _context.Cursos
                .Include(c => c.Horarios)
                .FirstOrDefaultAsync(c => c.IdCurso == id);

            if (curso == null)
            {
                TempData["MensajeError"] =
                    "No se encontró el curso seleccionado.";

                return RedirectToAction(nameof(Index));
            }

            // Validar la fecha solamente cuando se intenta activar
            if (activo)
            {
                if (curso.Horarios == null || !curso.Horarios.Any())
                {
                    TempData["MensajeError"] =
                        "No se puede activar el curso porque no tiene horarios. " +
                        "Primero debe agregar un horario desde Editar.";

                    return RedirectToAction(nameof(Index));
                }

                DateTime ultimaFecha = curso.Horarios
                    .Select(h => h.Fecha.Date.Add(h.HoraFin))
                    .Max();

                if (ultimaFecha <= DateTime.Now)
                {
                    TempData["MensajeError"] =
                        $"No se puede activar el curso '{curso.Nombre}' porque " +
                        "su fecha ya pasó. Primero debe actualizar los horarios desde Editar.";

                    return RedirectToAction(nameof(Index));
                }
            }

            // Activar o desactivar el curso
            curso.Activo = activo;

            await _context.SaveChangesAsync();

            TempData["MensajeExito"] = activo
                ? "El curso fue activado correctamente."
                : "El curso fue desactivado correctamente.";

            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        public async Task<IActionResult> AgregarHorario(CursoFormViewModel vm)
        {
            vm.NuevoHorario.IdCurso = vm.Curso.IdCurso;
            try
            {
                _service.AgregarHorario(vm.NuevoHorario);

                var matriculas = await _context.Matriculas
                    .Where(m => m.IdCurso == vm.Curso.IdCurso && m.Estado == "Activa")
                    .ToListAsync();

                var curso = await _context.Cursos
                    .Include(c => c.Profesor)
                    .FirstOrDefaultAsync(c => c.IdCurso == vm.Curso.IdCurso);

                foreach (var m in matriculas)
                {
                    await NotificacionHelper.EnviarNotificacionAsync(
                        _context, _emailService, m.IdAlumno, "Clase", "USER-09-003",
                        "Cambio de horario",
                        $"El horario del curso '{curso?.Nombre}' fue actualizado. Revisá tu agenda.");
                }

                if (curso?.Profesor?.UserId != null)
                {
                    await NotificacionHelper.EnviarNotificacionAsync(
                        _context, _emailService, curso.Profesor.UserId, "Clase", "PROF-09-002",
                        "Cambio de horario en tu curso",
                        $"El horario del curso '{curso.Nombre}' que impartís fue modificado.");
                }

                await _context.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                TempData["MensajeError"] = ex.Message;
            }

            return RedirectToAction(nameof(Editar), new { id = vm.Curso.IdCurso });
        }

        [HttpPost]
        public async Task<IActionResult> EliminarHorario(int idHorario, int idCurso)
        {
            try
            {
                // Guardar GoogleEventId antes de eliminar
                var horario = await _context.Horarios.FindAsync(idHorario);
                var googleEventId = horario?.GoogleEventId;

                _service.EliminarHorario(idHorario);

                var matriculas = await _context.Matriculas
                    .Where(m => m.IdCurso == idCurso && m.Estado == "Activa")
                    .ToListAsync();

                var curso = await _context.Cursos
                    .Include(c => c.Profesor)
                    .FirstOrDefaultAsync(c => c.IdCurso == idCurso);

                foreach (var m in matriculas)
                {
                    await NotificacionHelper.EnviarNotificacionAsync(
                        _context, _emailService, m.IdAlumno, "Clase", "USER-09-003",
                        "Cambio de horario",
                        $"El horario del curso '{curso?.Nombre}' fue actualizado. Revisá tu agenda.");
                }

                if (curso?.Profesor?.UserId != null)
                {
                    await NotificacionHelper.EnviarNotificacionAsync(
                        _context, _emailService, curso.Profesor.UserId, "Clase", "PROF-09-002",
                        "Cambio de horario en tu curso",
                        $"El horario del curso '{curso.Nombre}' que impartís fue modificado.");

                    // ── Google Calendar: eliminar evento del profesor ──
                    if (googleEventId != null && await _calendarService.TieneTokenAsync(curso.Profesor.UserId))
                    {
                        await _calendarService.EliminarEventoAsync(curso.Profesor.UserId, googleEventId);
                    }
                }

                await _context.SaveChangesAsync();
            }
            catch (Exception ex)
            {
                TempData["MensajeError"] = ex.Message;
            }

            return RedirectToAction(nameof(Editar), new { id = idCurso });
        }

        private async Task<List<Profesor>> ObtenerProfesoresConRolAsync()
        {
            var usuariosProfesores =
                await _userManager.GetUsersInRoleAsync("Profesor");

            var idsUsuarios = usuariosProfesores
                .Select(u => u.Id)
                .ToList();

            return await _context.Profesores
                .Where(p =>
                    p.Activo &&
                    p.UserId != null &&
                    idsUsuarios.Contains(p.UserId))
                .OrderBy(p => p.Nombre)
                .ThenBy(p => p.Apellidos)
                .ToListAsync();
        }

        private List<Horario> MapearHorarios(
      List<HorarioInputViewModel> inputs)
        {
            var horarios = new List<Horario>();

            foreach (var h in inputs)
            {
                if (string.IsNullOrWhiteSpace(h.Fecha) ||
                    string.IsNullOrWhiteSpace(h.HoraInicio) ||
                    string.IsNullOrWhiteSpace(h.HoraFin))
                {
                    continue;
                }

                if (!DateTime.TryParseExact(
                        h.Fecha,
                        "yyyy-MM-dd",
                        System.Globalization.CultureInfo.InvariantCulture,
                        System.Globalization.DateTimeStyles.None,
                        out var fecha))
                {
                    throw new Exception(
                        $"La fecha '{h.Fecha}' no tiene un formato válido.");
                }

                if (!TimeSpan.TryParse(
                        h.HoraInicio,
                        System.Globalization.CultureInfo.InvariantCulture,
                        out var horaInicio))
                {
                    throw new Exception(
                        $"La hora de inicio '{h.HoraInicio}' no es válida.");
                }

                if (!TimeSpan.TryParse(
                        h.HoraFin,
                        System.Globalization.CultureInfo.InvariantCulture,
                        out var horaFin))
                {
                    throw new Exception(
                        $"La hora final '{h.HoraFin}' no es válida.");
                }

                if (horaFin <= horaInicio)
                {
                    throw new Exception(
                        "La hora final debe ser posterior a la hora de inicio.");
                }

                horarios.Add(new Horario
                {
                    IdHorario = h.IdHorario,
                    Fecha = fecha,
                    HoraInicio = horaInicio,
                    HoraFin = horaFin
                });
            }

            return horarios;
        }
    }
}