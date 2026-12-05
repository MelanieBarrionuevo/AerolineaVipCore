using System.Globalization;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    // ======================================================================
    // Clase parcial de Aeronave: CALCULOS de la logica de negocio
    // Propiedades calculadas ([BsonIgnore], no se guardan en MongoDB) y metodos
    // con las reglas que usan los controladores.
    // ======================================================================
    public partial class Aeronave
    {
        // La flota de la aerolinea se limita a tres aeronaves Embraer Phenom 300E
        public const int MaximoFlota = 3;

        // Dashboard (MOD-12): aeronaves que pueden operar
        public static int ContarDisponibles(IEnumerable<Aeronave> aeronaves)
        {
            return aeronaves.Count(a => a.estado == "DISPONIBLE");
        }

        [BsonIgnore]
        public string ModeloTexto => modelo.fabricante + " " + modelo.nombre;

        [BsonIgnore]
        public string Texto => matricula + " · " + ModeloTexto;

        // Aeronave que aun no se guarda (formulario de creacion)
        [BsonIgnore]
        public bool EsNueva => string.IsNullOrEmpty(_id);

        // Plano de asientos en orden de numero
        [BsonIgnore]
        public List<AsientoAeronave> AsientosOrdenados => asientos.OrderBy(a => a.numeroAsiento).ToList();

        // Vuelos asignados (para el detalle)
        [BsonIgnore]
        public List<Vuelo> Vuelos { get; set; } = new();

        // Matricula en mayusculas y capacidad = cantidad de asientos del plano
        public void Normalizar()
        {
            matricula = (matricula ?? "").Trim().ToUpper();
            modelo.fabricante = (modelo.fabricante ?? "").Trim();
            modelo.nombre = (modelo.nombre ?? "").Trim();
            asientos = asientos.OrderBy(a => a.numeroAsiento).ToList();
            foreach (var a in asientos)
            {
                a.codigo = a.codigo.Trim().ToUpper();
                a.ubicacion = a.ubicacion.Trim();
            }
            modelo.capacidadAsientos = asientos.Count;
        }

        // Copia resumida que se embebe en cada vuelo
        public AeronaveVuelo Resumen()
        {
            return new AeronaveVuelo
            {
                aeronaveId = _id,
                matricula = matricula,
                modelo = modelo.nombre,
                fabricante = modelo.fabricante,
                capacidadAsientos = modelo.capacidadAsientos
            };
        }

        // Plano del Embraer Phenom 300E (el mismo de los datos del grupo)
        public static List<AsientoAeronave> PlanoPhenom300E()
        {
            return new List<AsientoAeronave>
            {
                new() { numeroAsiento = 1, codigo = "1D", fila = 1, lado = "D", ubicacion = "Fila 1, lado derecho, ventanilla (junto a la cabina de mando)" },
                new() { numeroAsiento = 2, codigo = "2D", fila = 2, lado = "D", ubicacion = "Fila 2, lado derecho, ventanilla" },
                new() { numeroAsiento = 3, codigo = "2I", fila = 2, lado = "I", ubicacion = "Fila 2, lado izquierdo, ventanilla (después de la puerta)" },
                new() { numeroAsiento = 4, codigo = "3D", fila = 3, lado = "D", ubicacion = "Fila 3, lado derecho, ventanilla" },
                new() { numeroAsiento = 5, codigo = "3I", fila = 3, lado = "I", ubicacion = "Fila 3, lado izquierdo, ventanilla" },
                new() { numeroAsiento = 6, codigo = "4D", fila = 4, lado = "D", ubicacion = "Fila 4, lado derecho, ventanilla (junto al baño)" },
                new() { numeroAsiento = 7, codigo = "4I", fila = 4, lado = "I", ubicacion = "Fila 4, lado izquierdo, ventanilla" }
            };
        }
    }

    public partial class AsientoAeronave
    {
        [BsonIgnore]
        public string LadoTexto => lado == "D" ? "Derecho" : "Izquierdo";
    }
}
