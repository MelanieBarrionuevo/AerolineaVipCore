using MoldeMVC_Core.Models;

namespace AerolineaVip.Pruebas
{
    // MOD-03 / MOD-05: capacidad de siete asientos, asiento ocupado y solicitudes concurrentes
    public class PruebasAsientos
    {
        private static readonly Aeronave Av01 = DatosPrueba.Phenom("AV-01");

        private static Vuelo VueloDePrueba() =>
            DatosPrueba.Vuelo("V-AS", new DateTime(2026, 12, 15), "UIO", "GYE", aeronave: Av01);

        [Fact(DisplayName = "CP-009 · Límite de siete asientos: se rechaza una octava ocupación")]
        public void CP009_LimiteDeSieteAsientos()
        {
            var vuelo = VueloDePrueba();
            var ocupados = Enumerable.Range(1, 7).Select(n => DatosPrueba.Asiento(vuelo, n, "P" + n)).ToList();
            var octavo = new Asignacion { vueloId = vuelo._id, pasajeroId = DatosPrueba.Id("PAX-P8"), numeroAsiento = 7 };

            var errores = octavo.ValidarAsiento(vuelo, Av01, ocupados);

            Assert.Contains(errores, e => e.StartsWith("El vuelo está lleno"));
        }

        [Fact(DisplayName = "PU-01 · Capacidad de aeronave: la disponibilidad nunca pasa de 7 ni baja de 0")]
        public void PU01_CapacidadDeAeronave()
        {
            var vuelo = VueloDePrueba();
            Assert.Equal(7, vuelo.Capacidad);

            var ocupados = Enumerable.Range(1, 7).Select(n => DatosPrueba.Asiento(vuelo, n, "P" + n)).ToList();
            Vuelo.CalcularOcupacion(new[] { vuelo }, ocupados);

            Assert.Equal(0, vuelo.AsientosDisponibles);
            Assert.True(Vuelo.FaltanAsientos(new List<Vuelo> { vuelo }, 1));
            Assert.Equal("No quedan asientos disponibles en este vuelo.", vuelo.AvisoDisponibilidad(1));
        }

        [Fact(DisplayName = "CP-012 · Asiento ya ocupado: la segunda asignación del mismo asiento se rechaza")]
        public void CP012_AsientoYaOcupado()
        {
            var vuelo = VueloDePrueba();
            var ocupados = new List<Asignacion> { DatosPrueba.Asiento(vuelo, 3, "ANA") };
            var otro = new Asignacion { vueloId = vuelo._id, pasajeroId = DatosPrueba.Id("PAX-LUIS"), numeroAsiento = 3 };

            var errores = otro.ValidarAsiento(vuelo, Av01, ocupados);

            Assert.Contains("El asiento ya no está disponible en ese vuelo.", errores);
        }

        [Fact(DisplayName = "RF-017 · El mismo pasajero no ocupa dos asientos del mismo vuelo")]
        public void RF017_PasajeroDuplicadoEnElVuelo()
        {
            var vuelo = VueloDePrueba();
            var ocupados = new List<Asignacion> { DatosPrueba.Asiento(vuelo, 1, "ANA") };
            var segundo = new Asignacion { vueloId = vuelo._id, pasajeroId = DatosPrueba.Id("PAX-ANA"), numeroAsiento = 2 };

            Assert.Contains("Ese pasajero ya tiene un asiento en ese vuelo.", segundo.ValidarAsiento(vuelo, Av01, ocupados));
        }

        [Fact(DisplayName = "PU-04 · Validación de asiento: un asiento que no existe en la aeronave no se acepta")]
        public void PU04_AsientoNoValido()
        {
            var vuelo = VueloDePrueba();
            var asignacion = new Asignacion { vueloId = vuelo._id, pasajeroId = DatosPrueba.Id("PAX-X"), numeroAsiento = 8 };

            Assert.Contains("Ese asiento no existe en la aeronave del vuelo.", asignacion.ValidarAsiento(vuelo, Av01, new List<Asignacion>()));
        }

        [Fact(DisplayName = "CP-013 · Solicitudes concurrentes: de dos pedidos del último asiento solo uno lo obtiene")]
        public void CP013_SolicitudesConcurrentes()
        {
            // Seis asientos ocupados y dos clientes piden el septimo.
            var vuelo = VueloDePrueba();
            var ocupados = Enumerable.Range(1, 6).Select(n => DatosPrueba.Asiento(vuelo, n, "P" + n)).ToList();
            var clienteA = new Asignacion { vueloId = vuelo._id, pasajeroId = DatosPrueba.Id("PAX-A"), numeroAsiento = 7 };
            var clienteB = new Asignacion { vueloId = vuelo._id, pasajeroId = DatosPrueba.Id("PAX-B"), numeroAsiento = 7 };

            // El primero que se guarda obtiene el asiento...
            Assert.Empty(clienteA.ValidarAsiento(vuelo, Av01, ocupados));
            ocupados.Add(clienteA);

            // ...y el segundo, al verificar de nuevo antes de guardar, es rechazado
            var errores = clienteB.ValidarAsiento(vuelo, Av01, ocupados);
            Assert.NotEmpty(errores);
            Assert.Contains("El asiento ya no está disponible en ese vuelo.", errores);
        }

        [Fact(DisplayName = "MOD-03 · Mapa de asientos: colores disponible, reservado y ocupado")]
        public void MOD03_ColoresDelMapaDeAsientos()
        {
            var vuelo = VueloDePrueba();
            var asignaciones = new List<Asignacion>
            {
                DatosPrueba.Asiento(vuelo, 1, "ANA", "PENDIENTE"),   // reserva sin pagar
                DatosPrueba.Asiento(vuelo, 2, "LUIS", "CONFIRMADA")  // reserva pagada
            };

            vuelo.CalcularAsientos(Av01, asignaciones);

            Assert.Equal("asiento-reservado", vuelo.Asientos.Single(a => a.Numero == 1).ClaseEstado);
            Assert.Equal("asiento-ocupado", vuelo.Asientos.Single(a => a.Numero == 2).ClaseEstado);
            Assert.Equal("asiento-disponible", vuelo.Asientos.Single(a => a.Numero == 3).ClaseEstado);
            Assert.Equal(5, vuelo.AsientosDisponibles);
        }
    }
}
