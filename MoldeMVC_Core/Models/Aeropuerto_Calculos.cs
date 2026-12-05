using System.Globalization;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    // ======================================================================
    // Clase parcial de Aeropuerto: CALCULOS de la logica de negocio
    // Propiedades calculadas ([BsonIgnore], no se guardan en MongoDB) y metodos
    // con las reglas que usan los controladores.
    // ======================================================================
    public partial class Aeropuerto
    {
        [BsonIgnore]
        public string Texto => codigoIATA + " - " + localidad;

        [BsonIgnore]
        public string EstadoTexto => activo ? "Activo" : "Inactivo";

        // Color del estado en la lista
        [BsonIgnore]
        public string EstadoClase => activo ? "text-bg-success" : "text-bg-secondary";

        // " desde Quito" para los titulos de destinos (vacio si no hay origen)
        public static string DesdeTexto(Aeropuerto? origen)
        {
            return origen == null ? "" : " desde " + origen.localidad;
        }

        // Aeropuerto que aun no se guarda (formulario de creacion)
        [BsonIgnore]
        public bool EsNuevo => string.IsNullOrEmpty(_id);

        public void Normalizar()
        {
            codigoIATA = (codigoIATA ?? "").Trim().ToUpper();
            nombre = (nombre ?? "").Trim();
            localidad = (localidad ?? "").Trim();
        }

        // Copia resumida que se embebe en rutas y vuelos
        public AeropuertoResumen Resumen()
        {
            return new AeropuertoResumen { aeropuertoId = _id, codigoIATA = codigoIATA, nombre = nombre, localidad = localidad };
        }
    }
}
