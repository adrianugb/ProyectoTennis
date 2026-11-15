function mostrarVista(id) {
    document.querySelectorAll('#dashboard-view .vista').forEach(function (v) {
        v.classList.remove('active');
    });

    var target = document.getElementById(id);
    if (target) {
        target.classList.add('active');
    }

    window.scrollTo(0, 0);
}

window.addEventListener('load', function () {
    const ctxSesiones = document.getElementById('graficoSesiones');
    const ctxSeguimiento = document.getElementById('graficoSeguimiento');

    if (ctxSesiones && typeof Chart !== 'undefined') {
        new Chart(ctxSesiones, {
            type: 'doughnut',
            data: {
                labels: ['Mañana', 'Tarde', 'Noche'],
                datasets: [{
                    data: [8, 12, 5],
                    backgroundColor: ['#a5c422', '#c7db6d', '#e4efb2'],
                    borderWidth: 0
                }]
            },
            options: {
                plugins: {
                    legend: {
                        position: 'bottom'
                    }
                },
                responsive: true,
                maintainAspectRatio: false
            }
        });
    }

    if (ctxSeguimiento && typeof Chart !== 'undefined') {
        new Chart(ctxSeguimiento, {
            type: 'line',
            data: {
                labels: ['Sem 1', 'Sem 2', 'Sem 3', 'Sem 4'],
                datasets: [{
                    data: [72, 78, 81, 88],
                    borderColor: '#a5c422',
                    backgroundColor: 'rgba(165,196,34,0.15)',
                    fill: true,
                    tension: 0.4
                }]
            },
            options: {
                plugins: {
                    legend: {
                        display: false
                    }
                },
                responsive: true,
                maintainAspectRatio: false
            }
        });
    }

    async function aplicarFiltroDashboardAdmin() {
        const fechaInicio = document.getElementById('filtroFechaInicio').value;
        const fechaFin = document.getElementById('filtroFechaFin').value;

        if (!fechaInicio || !fechaFin) {
            alert('Selecciona ambas fechas antes de aplicar el filtro.');
            return;
        }

        try {
            const resp = await fetch(`/Home/FiltrarDashboardAdmin?fechaInicio=${fechaInicio}&fechaFin=${fechaFin}`);
            if (!resp.ok) {
                alert('No se pudo aplicar el filtro. Intenta de nuevo.');
                return;
            }
            const html = await resp.text();
            document.getElementById('dashboard-admin').innerHTML = html;
        } catch (err) {
            console.error(err);
            alert('Ocurrió un error al filtrar el dashboard.');
        }
    }

    function aplicarPeriodoRapido() {
        const select = document.getElementById('filtroPeriodoRapido');
        const hoy = new Date();
        let inicio, fin = hoy;

        switch (select.value) {
            case '7':
                inicio = new Date(hoy);
                inicio.setDate(hoy.getDate() - 7);
                break;
            case 'mes':
                inicio = new Date(hoy.getFullYear(), hoy.getMonth(), 1);
                break;
            case 'trimestre':
                inicio = new Date(hoy);
                inicio.setMonth(hoy.getMonth() - 3);
                break;
            default:
                return;
        }

        document.getElementById('filtroFechaInicio').value = inicio.toISOString().slice(0, 10);
        document.getElementById('filtroFechaFin').value = fin.toISOString().slice(0, 10);
        aplicarFiltroDashboardAdmin();
    }
});


async function filtrarDashboardProfesor(idProfesor) {
    if (!idProfesor) return;

    try {
        const respuesta = await fetch(
            `/Home/FiltrarDashboardProfesor?idProfesor=${encodeURIComponent(idProfesor)}`
        );

        if (!respuesta.ok) {
            throw new Error("No se pudo cargar el profesor.");
        }

        const html = await respuesta.text();

        document.getElementById("dashboard-profesor-dashboard").innerHTML = html;

        mostrarVista("dashboard-profesor-dashboard");

    } catch (error) {
        console.error(error);
        alert("Ocurrió un error al cargar el reporte del profesor.");
    }
}


async function cargarDashboardProfesor() {
    try {
        const respuesta = await fetch("/Home/CargarDashboardProfesor");

        if (!respuesta.ok) {
            throw new Error("No se pudo cargar el Dashboard del Profesor.");
        }

        const html = await respuesta.text();

        document.getElementById("dashboard-profesor-dashboard").innerHTML = html;

        mostrarVista("dashboard-profesor-dashboard");

    } catch (error) {
        console.error(error);
        alert("Ocurrió un error al cargar el Dashboard del Profesor.");
    }
}


async function cargarDashboardAlumno() {
    try {
        const respuesta = await fetch("/Home/CargarDashboardAlumno");

        if (!respuesta.ok) {
            throw new Error("No se pudo cargar el Dashboard del Alumno.");
        }

        const html = await respuesta.text();

        document.getElementById("dashboard-usuario-dashboard").innerHTML = html;

        mostrarVista("dashboard-usuario-dashboard");

    } catch (error) {
        console.error(error);
        alert("Ocurrió un error al cargar el Dashboard del Alumno.");
    }
}

async function filtrarDashboardAlumno(idAlumno) {
    if (!idAlumno) return;

    try {
        const respuesta = await fetch(
            `/Home/FiltrarDashboardAlumno?idAlumno=${encodeURIComponent(idAlumno)}`
        );

        if (!respuesta.ok) {
            throw new Error("No se pudo cargar la información del alumno.");
        }

        const html = await respuesta.text();

        document.getElementById("dashboard-usuario-dashboard").innerHTML = html;

        mostrarVista("dashboard-usuario-dashboard");

    } catch (error) {
        console.error(error);
        alert("Ocurrió un error al cargar el reporte del alumno.");
    }
}
