
namespace ProyectoGrupalTennis.Models
{
    public class DashboardAlumnoViewModel
    {
        public string? IdAlumnoSeleccionado { get; set; }

        public string NombreAlumno { get; set; } = "";

        public int CursosMatriculados { get; set; }

        public int ClasesProgramadas { get; set; }

        public int ClasesFinalizadas { get; set; }

        public int TotalEvaluaciones { get; set; }

        public double NivelTecnicoPromedio { get; set; }

        public List<CursoAlumnoResumenViewModel> Cursos { get; set; } = new();

        public List<Microsoft.AspNetCore.Mvc.Rendering.SelectListItem> Alumnos { get; set; } = new();
    }

    public class CursoAlumnoResumenViewModel
    {
        public string NombreCurso { get; set; } = "";

        public string NombreProfesor { get; set; } = "";

        public string Estado { get; set; } = "";
    }
}
