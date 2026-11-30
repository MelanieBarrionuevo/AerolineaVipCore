using System.Globalization;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    // ======================================================================
    // Clase parcial de DatosEmisor: CALCULOS de la logica de negocio
    // Propiedades calculadas ([BsonIgnore], no se guardan en MongoDB) y metodos
    // con las reglas que usan los controladores.
    // ======================================================================
    public partial class DatosEmisor
    {
        // Pantalla 16: leyenda que se usa si el emisor no tiene una propia
        public const string LeyendaPredeterminada =
            "Comprobante académico de una operación simulada. No constituye factura tributaria ni documento autorizado.";

        [BsonIgnore]
        public string TelefonoTexto => string.IsNullOrWhiteSpace(telefono) ? "—" : telefono;

        [BsonIgnore]
        public string CorreoTexto => string.IsNullOrWhiteSpace(correo) ? "—" : correo;

        public void Normalizar()
        {
            nombreComercial = nombreComercial.Trim();
            identificacion = identificacion.Trim();
            direccion = direccion.Trim();
            telefono = string.IsNullOrWhiteSpace(telefono) ? null : telefono.Trim();
            correo = string.IsNullOrWhiteSpace(correo) ? null : correo.Trim();
            leyendaComprobante = leyendaComprobante.Trim();
        }
    }
}
