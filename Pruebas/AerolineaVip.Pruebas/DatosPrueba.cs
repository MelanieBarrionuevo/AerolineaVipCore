using MoldeMVC_Core.Models;

namespace AerolineaVip.Pruebas
{
    // Datos de prueba del enunciado (13.7.1): AV-01/02/03 Embraer Phenom 300E de 7 asientos,
    // ruta Guayaquil (mar/jue/sab), pasajeros ficticios. Se arman en memoria: no se usa la base.
    public static class DatosPrueba
    {
        public static AeropuertoResumen Aeropuerto(string iata, string localidad)
        {
            return new AeropuertoResumen { aeropuertoId = Id(iata), codigoIATA = iata, nombre = "Aeropuerto " + localidad, localidad = localidad };
        }

        // Id de 24 caracteres hexadecimales a partir de un texto (formato ObjectId)
        public static string Id(string texto)
        {
            var hex = string.Concat(texto.Select(c => ((int)c).ToString("x2")));
            return hex.PadRight(24, '0').Substring(0, 24);
        }

        public static Aeronave Phenom(string matricula, string estado = "DISPONIBLE")
        {
            var asientos = Aeronave.PlanoPhenom300E();
            return new Aeronave
            {
                _id = Id(matricula),
                matricula = matricula,
                estado = estado,
                modelo = new ModeloAeronave { fabricante = "Embraer", nombre = "Phenom 300E", capacidadAsientos = asientos.Count },
                asientos = asientos
            };
        }

        // Ruta Quito -> Guayaquil: martes (2), jueves (4) y sabado (6), 09:00 - 10:00
        public static Ruta RutaGuayaquil()
        {
            return new Ruta
            {
                _id = Id("RUTA-GYE"),
                origen = Aeropuerto("UIO", "Quito"),
                destino = Aeropuerto("GYE", "Guayaquil"),
                tarifaReferencial = 450,
                frecuencias = new List<FrecuenciaRuta>
                {
                    new() { idSql = 1, diaSemana = 2, horaSalida = "09:00", horaLlegada = "10:00" },
                    new() { idSql = 2, diaSemana = 4, horaSalida = "09:00", horaLlegada = "10:00" },
                    new() { idSql = 3, diaSemana = 6, horaSalida = "09:00", horaLlegada = "10:00" }
                }
            };
        }

        public static Vuelo Vuelo(string id, DateTime fecha, string origen, string destino,
                                  string salida = "09:00", string llegada = "10:00", Aeronave? aeronave = null, int? diaSemana = null)
        {
            return new Vuelo
            {
                _id = Id(id),
                idSql = 1,
                fechaOperacion = fecha.Date,
                estado = "PROGRAMADO",
                ruta = new RutaVuelo
                {
                    rutaId = Id("RUTA-" + origen + destino),
                    tarifaReferencial = 450,
                    origen = Aeropuerto(origen, origen),
                    destino = Aeropuerto(destino, destino)
                },
                frecuencia = new FrecuenciaVuelo
                {
                    idSql = 1,
                    diaSemana = diaSemana ?? MoldeMVC_Core.Models.Vuelo.DiaSemana(fecha),
                    horaSalida = salida,
                    horaLlegada = llegada
                },
                aeronave = (aeronave ?? Phenom("AV-01")).Resumen()
            };
        }

        public static Asignacion Asiento(Vuelo vuelo, int numeroAsiento, string pasajero, string estado = "CONFIRMADA")
        {
            return new Asignacion
            {
                _id = Id("ASG-" + vuelo._id.Substring(0, 4) + numeroAsiento + pasajero),
                reservaId = Id("RES-" + pasajero),
                pasajeroId = Id("PAX-" + pasajero),
                vueloId = vuelo._id,
                numeroAsiento = numeroAsiento,
                importeTramo = 450,
                estado = estado
            };
        }

        // El primer martes a partir de una fecha (dia de operacion de la ruta Guayaquil)
        public static DateTime ProximoMartes(DateTime desde)
        {
            var dia = desde.Date;
            while (dia.DayOfWeek != DayOfWeek.Tuesday) dia = dia.AddDays(1);
            return dia;
        }
    }
}
