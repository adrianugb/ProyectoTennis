
namespace ProyectoGrupalTennis.Models
{
    public class DashboardProfesorViewModel
    {
        public int? IdProfesorSeleccionado { get; set; }

        public string NombreProfesor { get; set; } = "";

        public int ClasesImpartidas { get; set; }

        public int AlumnosActivos { get; set; }

        public int TotalEvaluaciones { get; set; }

        public int CursosAsignados { get; set; }

        public List<CursoProfesorResumenViewModel> Cursos { get; set; } = new();

        public List<Microsoft.AspNetCore.Mvc.Rendering.SelectListItem> Profesores { get; set; } = new();
    }

    public class CursoProfesorResumenViewModel
    {
        public string NombreCurso { get; set; } = "";

        public int AlumnosMatriculados { get; set; }

        public string Estado { get; set; } = "";
    }
}
