using MoldeMVC_Core.Models;
using MongoDB.Bson;
using MongoDB.Driver;

namespace MoldeMVC_Core.Data
{
    // ======================================================================
    // Contexto de MongoDB: un IMongoCollection<T>
    // por cada una de las 11 colecciones de AerolineaVIP_MongoBD.
    // ======================================================================
    public class AerolineaMongoContext
    {
        public IMongoDatabase Database { get; }
        public IMongoCollection<Catalogo> Catalogos { get; }
        public IMongoCollection<Aeropuerto> Aeropuertos { get; }
        public IMongoCollection<Ruta> Rutas { get; }
        public IMongoCollection<Aeronave> Aeronaves { get; }
        public IMongoCollection<Vuelo> Vuelos { get; }
        public IMongoCollection<Pasajero> Pasajeros { get; }
        public IMongoCollection<Itinerario> Itinerarios { get; }
        public IMongoCollection<Reserva> Reservas { get; }
        public IMongoCollection<Asignacion> Asignaciones { get; }
        public IMongoCollection<Compra> Compras { get; }
        public IMongoCollection<DatosEmisor> DatosEmisor { get; }

        public AerolineaMongoContext(IMongoDatabase database)
        {
            Database = database;
            Catalogos = database.GetCollection<Catalogo>("catalogos");
            Aeropuertos = database.GetCollection<Aeropuerto>("aeropuertos");
            Rutas = database.GetCollection<Ruta>("rutas");
            Aeronaves = database.GetCollection<Aeronave>("aeronaves");
            Vuelos = database.GetCollection<Vuelo>("vuelos");
            Pasajeros = database.GetCollection<Pasajero>("pasajeros");
            Itinerarios = database.GetCollection<Itinerario>("itinerarios");
            Reservas = database.GetCollection<Reserva>("reservas");
            Asignaciones = database.GetCollection<Asignacion>("asignaciones");
            Compras = database.GetCollection<Compra>("compras");
            DatosEmisor = database.GetCollection<DatosEmisor>("datosEmisor");
        }

        // Estados de asignacion que ocupan un asiento (ocupaInventario = true en el catalogo)
        public async Task<List<string>> EstadosQueOcupanAsync()
        {
            return await Catalogos
                .Find(c => c.tipo == "EstadoAsignacion" && c.ocupaInventario == true)
                .Project(c => c.codigo)
                .ToListAsync();
        }

        // Asignaciones que ocupan asiento, con un filtro adicional (igual que en la guia)
        public async Task<List<Asignacion>> ObtenerAsignacionesQueOcupanAsync(FilterDefinition<Asignacion> filtro)
        {
            var estadosQueOcupan = await EstadosQueOcupanAsync();

            var filtroOcupan = Builders<Asignacion>.Filter.In(a => a.estado, estadosQueOcupan);

            return await Asignaciones
                .Find(Builders<Asignacion>.Filter.And(filtro, filtroOcupan))
                .ToListAsync();
        }

        // Valores de un tipo de catalogo (EstadoVuelo, TipoDocumentoIdentidad, MarcaTarjeta...)
        public async Task<List<Catalogo>> ObtenerCatalogoAsync(string tipo)
        {
            return await Catalogos
                .Find(c => c.tipo == tipo)
                .SortBy(c => c.codigo)
                .ToListAsync();
        }

        // Cuantos documentos de una coleccion usan un valor en un campo (integridad al eliminar catalogos)
        public async Task<long> ContarUsosAsync(string coleccion, string campo, string valor)
        {
            return await Database.GetCollection<BsonDocument>(coleccion)
                .CountDocumentsAsync(Builders<BsonDocument>.Filter.Eq(campo, valor));
        }

        // Filtro por _id. Un id que no es ObjectId no encuentra nada (el controlador responde 404)
        public static FilterDefinition<T> FiltroId<T>(string? id)
        {
            return Builders<T>.Filter.Eq("_id", ObjectId.TryParse(id, out _) ? id : ObjectId.Empty.ToString());
        }

        // Siguiente idSql (los validadores $jsonSchema lo exigen).
        // arreglo = arreglo embebido (frecuencias, pagos, comprobantes...); campo = "checkIn.idSql", etc.
        public async Task<int> SiguienteIdSqlAsync<T>(IMongoCollection<T> coleccion, string? arreglo = null, string campo = "idSql")
        {
            var pipeline = new List<BsonDocument>();
            var ruta = campo;
            if (arreglo != null)
            {
                pipeline.Add(new BsonDocument("$unwind", "$" + arreglo));
                ruta = arreglo + "." + campo;
            }
            pipeline.Add(new BsonDocument("$group", new BsonDocument
            {
                { "_id", BsonNull.Value },
                { "maximo", new BsonDocument("$max", "$" + ruta) }
            }));

            var resultado = await Database.GetCollection<BsonDocument>(coleccion.CollectionNamespace.CollectionName)
                .Aggregate<BsonDocument>(pipeline)
                .FirstOrDefaultAsync();

            return resultado == null || resultado["maximo"].IsBsonNull ? 1 : resultado["maximo"].ToInt32() + 1;
        }

        //traduce los errores de escritura de MongoDB a mensajes
        // amigables, sin nombres de colecciones, indices ni Ids tecnicos.
        private static readonly Dictionary<string, string> MensajesDuplicado = new()
        {
            ["tipo_1_codigo_1"] = "Ese código ya existe en ese tipo de catálogo.",
            ["codigoIATA_1"] = "Ya existe un aeropuerto con ese código IATA.",
            ["matricula_1"] = "Ya existe una aeronave con esa matrícula.",
            ["tipoDocumento.codigo_1_numeroDocumento_1"] = "Ya existe un pasajero con ese documento.",
            ["referencia_1"] = "Ya existe un itinerario con esa referencia.",
            ["idSql_1"] = "Ya existe un registro con ese identificador. Intente nuevamente."
        };

        public static string MensajeError(MongoWriteException ex)
        {
            if (ex.WriteError?.Category == ServerErrorCategory.DuplicateKey)
            {
                var detalle = ex.WriteError.Message ?? "";
                foreach (var item in MensajesDuplicado)
                {
                    if (detalle.Contains("index: " + item.Key + " "))
                    {
                        return item.Value;
                    }
                }
                return "Ya existe un registro con esos datos.";
            }

            // el documento no cumple el $jsonSchema de la coleccion
            if (ex.WriteError?.Code == 121)
            {
                return "Los datos no cumplen las reglas de la base de datos. Revise los valores ingresados.";
            }

            return "No se pudo guardar la información. Intente nuevamente.";
        }

        // Fecha y hora de Ecuador guardada tal cual (igual que los datos migrados de SQL Server)
        public static DateTime Ahora()
        {
            return DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Utc);
        }

        public static DateTime SoloFecha(DateTime fecha)
        {
            return DateTime.SpecifyKind(fecha.Date, DateTimeKind.Utc);
        }
    }
}
