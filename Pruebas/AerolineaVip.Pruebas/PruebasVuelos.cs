using MoldeMVC_Core.Models;

namespace AerolineaVip.Pruebas
{
    // MOD-02 / MOD-03: programacion de vuelos, dias de operacion, aeronaves e itinerarios
    public class PruebasVuelos
    {
        [Fact(DisplayName = "CP-006 · Día de operación no válido: un vuelo fuera del día de la frecuencia se rechaza")]
        public void CP006_DiaDeOperacionNoValido()
        {
            var ruta = DatosPrueba.RutaGuayaquil();
            var miercoles = DatosPrueba.ProximoMartes(DateTime.Today).AddDays(1);
            // Frecuencia 1 = martes, pero la fecha cae miercoles
            var vuelo = DatosPrueba.Vuelo("V-MIE", miercoles, "UIO", "GYE", diaSemana: 2);

            var errores = vuelo.ErroresProgramacion(null, ruta, DatosPrueba.Phenom("AV-01"), false);

            Assert.Contains(errores, e => e.Campo == "fechaOperacion");
            Assert.NotNull(vuelo.ValidarDiaFrecuencia());
        }

        [Fact(DisplayName = "CP-005 · Búsqueda por origen, destino y fecha: devuelve solo los vuelos de esa ruta")]
        public void CP005_BusquedaPorOrigenDestinoYFecha()
        {
            var martes = DatosPrueba.ProximoMartes(DateTime.Today);
            Assert.Empty(Itinerario.ValidarBusqueda("UIO", "GYE", martes, 2, DateTime.Today));

            var manana = DatosPrueba.Vuelo("B-UIOGYE-1", martes, "UIO", "GYE", "09:00", "10:00");
            var noche = DatosPrueba.Vuelo("B-UIOGYE-2", martes, "UIO", "GYE", "19:00", "20:00");
            var otraRuta = DatosPrueba.Vuelo("B-UIOMEC", martes, "UIO", "MEC", "09:00", "10:00");
            var regreso = DatosPrueba.Vuelo("B-GYEUIO", martes, "GYE", "UIO", "14:00", "15:00");

            var opciones = Itinerario.ArmarOpciones(new[] { manana, noche, otraRuta, regreso }, "UIO", "GYE", false);

            Assert.Equal(2, opciones.Count);
            Assert.All(opciones, o => Assert.Single(o.tramos));
            Assert.Contains(opciones, o => o.tramos[0].vueloId == manana._id);
            Assert.Contains(opciones, o => o.tramos[0].vueloId == noche._id);
        }

        [Fact(DisplayName = "CP-025 · Reporte de ocupación: disponibles = capacidad - asientos ocupados")]
        public void CP025_ReporteDeOcupacion()
        {
            var dia = new DateTime(2026, 12, 15);
            var conReservas = DatosPrueba.Vuelo("R-1", dia, "UIO", "GYE");
            var vacio = DatosPrueba.Vuelo("R-2", dia, "GYE", "UIO", "14:00", "15:00");
            var ocupan = new List<Asignacion>
            {
                DatosPrueba.Asiento(conReservas, 1, "ANA", "CONFIRMADA"),
                DatosPrueba.Asiento(conReservas, 2, "LUIS", "PENDIENTE"),
                DatosPrueba.Asiento(conReservas, 3, "EVA", "CONFIRMADA")
            };

            Vuelo.CalcularOcupacion(new[] { conReservas, vacio }, ocupan);

            Assert.Equal(7, conReservas.Capacidad);
            Assert.Equal(3, conReservas.AsientosOcupados);
            Assert.Equal(4, conReservas.AsientosDisponibles);
            Assert.Equal(0, vacio.AsientosOcupados);
            Assert.Equal(7, vacio.AsientosDisponibles);
        }

        [Fact(DisplayName = "PU-02 · Validación de itinerario: un vuelo en su día de operación sí es válido")]
        public void PU02_DiaDeOperacionValido()
        {
            var ruta = DatosPrueba.RutaGuayaquil();
            var martes = DatosPrueba.ProximoMartes(DateTime.Today);
            var vuelo = DatosPrueba.Vuelo("V-MAR", martes, "UIO", "GYE", diaSemana: 2);

            var errores = vuelo.ErroresProgramacion(null, ruta, DatosPrueba.Phenom("AV-01"), false);

            Assert.Empty(errores);
            Assert.Null(vuelo.ValidarDiaFrecuencia());
        }

        [Fact(DisplayName = "CP-007 · Verificación de horarios: se muestra la hora y el sentido correctos")]
        public void CP007_VerificacionDeHorarios()
        {
            var vuelo = DatosPrueba.Vuelo("V-HOR", new DateTime(2026, 12, 15), "UIO", "GYE", "09:00:00", "10:00:00");

            Assert.Equal("09:00 - 10:00", vuelo.HorarioTexto);
            Assert.Equal("UIO → GYE", vuelo.RutaTexto);
            Assert.Equal(new DateTime(2026, 12, 15, 9, 0, 0), vuelo.Salida);
        }

        [Fact(DisplayName = "CP-008 · Viaje a Galápagos con escala: los cuatro tramos se muestran en orden")]
        public void CP008_GalapagosCuatroTramosEnOrden()
        {
            var domingo = new DateTime(2026, 12, 13);
            var t1 = DatosPrueba.Vuelo("T1", domingo, "UIO", "GYE", "07:00", "08:00");
            var t2 = DatosPrueba.Vuelo("T2", domingo, "GYE", "GPS", "09:30", "11:00");
            var t3 = DatosPrueba.Vuelo("T3", domingo, "GPS", "GYE", "15:00", "16:30");
            var t4 = DatosPrueba.Vuelo("T4", domingo, "GYE", "UIO", "18:00", "19:00");

            // Los tramos llegan desordenados, como podrian venir de la base
            var itinerario = new Itinerario
            {
                referencia = "GPS-DOM",
                nombre = "Galápagos dominical",
                tramos = new List<TramoItinerario>
                {
                    new() { orden = 3, vueloId = t3._id },
                    new() { orden = 1, vueloId = t1._id },
                    new() { orden = 4, vueloId = t4._id },
                    new() { orden = 2, vueloId = t2._id }
                }
            };
            itinerario.CalcularTramos(new[] { t1, t2, t3, t4 });

            Assert.Equal(4, itinerario.Vuelos.Count);
            Assert.Equal(new[] { t1, t2, t3, t4 }, itinerario.Vuelos);
            Assert.Equal(2, itinerario.NumeroTramo(t2));
        }

        [Fact(DisplayName = "PU-03 · Continuidad de tramos: una conexión sin tiempo suficiente se rechaza")]
        public void PU03_ContinuidadDeTramos()
        {
            // Espera valida: de 60 a 240 minutos en la escala
            Assert.True(Ruta.Conecta("08:00", "09:30"));
            Assert.False(Ruta.Conecta("08:00", "08:30"));   // muy corta
            Assert.False(Ruta.Conecta("08:00", "13:00"));   // muy larga
            Assert.False(Ruta.Conecta("10:00", "09:00"));   // sale antes de llegar

            // Una opcion con escala solo se arma si el destino del tramo 1 es el origen del tramo 2
            var dia = new DateTime(2026, 12, 13);
            var a = DatosPrueba.Vuelo("A", dia, "UIO", "GYE", "07:00", "08:00");
            var b = DatosPrueba.Vuelo("B", dia, "MEC", "GPS", "09:30", "11:00");
            Assert.Empty(Itinerario.ArmarOpciones(new[] { a, b }, "UIO", "GPS", true));
        }

        [Fact(DisplayName = "CP-010 · Asignación de aeronave: se rechaza un horario solapado de la misma aeronave")]
        public void CP010_ConflictoHorarioDeAeronave()
        {
            var dia = new DateTime(2026, 12, 15);
            var existente = DatosPrueba.Vuelo("V1", dia, "UIO", "GYE", "09:00", "10:00");
            var solapado = DatosPrueba.Vuelo("V2", dia, "UIO", "MEC", "09:30", "10:30");
            var libre = DatosPrueba.Vuelo("V3", dia, "UIO", "MEC", "14:00", "15:00");

            Assert.Same(existente, solapado.BuscarCruce(new[] { existente }));
            Assert.Null(libre.BuscarCruce(new[] { existente }));
        }

        [Fact(DisplayName = "CP-011 · Aeronave no disponible: no se acepta asignarla a un vuelo nuevo")]
        public void CP011_AeronaveNoDisponible()
        {
            var ruta = DatosPrueba.RutaGuayaquil();
            var martes = DatosPrueba.ProximoMartes(DateTime.Today);
            var enMantenimiento = DatosPrueba.Phenom("AV-03", "MANTENIMIENTO");
            var vuelo = DatosPrueba.Vuelo("V-NOD", martes, "UIO", "GYE", aeronave: enMantenimiento, diaSemana: 2);

            var errores = vuelo.ErroresProgramacion(null, ruta, enMantenimiento, false);

            Assert.Contains(errores, e => e.Campo == "aeronave.aeronaveId");
        }
    }
}
