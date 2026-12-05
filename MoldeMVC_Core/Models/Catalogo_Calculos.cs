using System.Globalization;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    // ======================================================================
    // Clase parcial de Catalogo: CALCULOS de la logica de negocio
    // Propiedades calculadas ([BsonIgnore], no se guardan en MongoDB) y metodos
    // con las reglas que usan los controladores.
    // ======================================================================
    public partial class Catalogo
    {
        // Los 14 tipos de catalogo que existen en la base
        public static readonly string[] Tipos =
        {
            "EstadoAeronave", "EstadoVuelo", "EstadoItinerario", "EstadoReserva", "EstadoCompra",
            "EstadoPago", "EstadoCheckIn", "EstadoComprobante", "EstadoAsignacion",
            "TipoDocumentoIdentidad", "TipoComprobante", "Moneda", "MetodoPago", "MarcaTarjeta"
        };

        // Donde se usa cada tipo (coleccion y campo): un codigo en uso no se elimina
        public static readonly Dictionary<string, (string coleccion, string campo)> UsosPorTipo = new()
        {
            ["EstadoAeronave"] = ("aeronaves", "estado"),
            ["EstadoVuelo"] = ("vuelos", "estado"),
            ["EstadoItinerario"] = ("itinerarios", "estado"),
            ["EstadoReserva"] = ("reservas", "estado"),
            ["EstadoCompra"] = ("compras", "estado"),
            ["EstadoPago"] = ("compras", "pagos.estado"),
            ["EstadoCheckIn"] = ("asignaciones", "checkIn.estado"),
            ["EstadoComprobante"] = ("compras", "comprobantes.estado"),
            ["EstadoAsignacion"] = ("asignaciones", "estado"),
            ["TipoDocumentoIdentidad"] = ("pasajeros", "tipoDocumento.codigo"),
            ["TipoComprobante"] = ("compras", "comprobantes.tipo"),
            ["Moneda"] = ("compras", "moneda"),
            ["MetodoPago"] = ("compras", "pagos.metodoPago"),
            ["MarcaTarjeta"] = ("compras", "pagos.marcaTarjeta")
        };

        [BsonIgnore]
        public string Texto => codigo + " - " + descripcion;

        // Descripcion sin la nota «(simulación académica)» (botones del pago)
        [BsonIgnore]
        public string DescripcionCorta => (descripcion ?? "").Replace(" (simulación académica)", "");

        // Deja solo los campos que usa cada tipo y el codigo en mayusculas
        public void Normalizar()
        {
            codigo = (codigo ?? "").Trim().ToUpper();
            descripcion = (descripcion ?? "").Trim();
            var esAsignacion = tipo == "EstadoAsignacion";
            var esMarca = tipo == "MarcaTarjeta";
            if (!esAsignacion) { ocupaInventario = null; estadoVisual = null; }
            if (tipo != "MetodoPago") { activo = null; }
            if (!esMarca) { activa = null; longitudNumero = null; longitudCodigoSeguridad = null; prefijosReferencia = null; rutaLogo = null; }
        }

        // Color del estado en pantalla (badge de Bootstrap)
        public static string ClaseEstado(string? estado)
        {
            return estado switch
            {
                "DISPONIBLE" or "CONFIRMADO" or "ACTIVO" or "APROBADO" or "PAGADA" or "EMITIDO" or "COMPLETADO" => "text-bg-success",
                "CONFIRMADA" => "text-bg-danger",
                "PENDIENTE" => "text-bg-primary",
                "PROGRAMADO" => "text-bg-info",
                _ => "text-bg-secondary"
            };
        }

        public static string Dinero(decimal valor)
        {
            return "$ " + valor.ToString("N2", CultureInfo.InvariantCulture);
        }
    }
}
