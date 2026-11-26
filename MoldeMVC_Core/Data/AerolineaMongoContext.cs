using MongoDB.Driver;

namespace MoldeMVC_Core.Data
{
    public class AerolineaMongoContext
    {
        public IMongoDatabase Database { get; }

        // Las 14 colecciones operacionales del enunciado (11.3.2), con el nombre
        // EXACTO que crea database/Init_MongoDB_AerolineaVIP.js (sensible a mayusculas).
        public static readonly string[] NombresColecciones =
        {
            "aeropuertos", "rutas", "aeronaves", "vuelos", "itinerarios",
            "tramosItinerario", "pasajeros", "reservas", "reservaPasajeroVuelo",
            "compras", "pagos", "checkIn", "comprobantes", "auditoria"
        };

        public AerolineaMongoContext(IMongoDatabase database)
        {
            Database = database;
            // En el siguiente paso (modelos) se agrega aqui un
            // IMongoCollection<T> por cada coleccion.
        }
    }
}
