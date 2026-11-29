using System.Globalization;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    // ======================================================================
    // Clase parcial de Ruta: CALCULOS de la logica de negocio
    // Propiedades calculadas ([BsonIgnore], no se guardan en MongoDB) y metodos
    // con las reglas que usan los controladores.
    // ======================================================================
    public partial class Ruta
    {
        [BsonIgnore]
        public string Codigo => origen.codigoIATA + "-" + destino.codigoIATA;

        [BsonIgnore]
        public string Nombre => origen.localidad + " – " + destino.localidad;

        [BsonIgnore]
        public string Texto => Codigo + " (" + Nombre + ")";

        [BsonIgnore]
        public string TarifaTexto => Catalogo.Dinero(tarifaReferencial);

        [BsonIgnore]
        public string EstadoTexto => activa ? "Activa" : "Inactiva";

        [BsonIgnore]
        public string DiasTexto => string.Join(", ", frecuencias.Where(f => f.activa).Select(f => f.diaSemana).Distinct().OrderBy(d => d).Select(d => Vuelo.NombreDia(d)));

        // Horas como en los datos del grupo ("09:00:00") y frecuencias ordenadas
        public void NormalizarFrecuencias()
        {
            foreach (var f in frecuencias)
            {
                f.horaSalida = Vuelo.Hora(f.horaSalida) + ":00";
                f.horaLlegada = Vuelo.Hora(f.horaLlegada) + ":00";
            }
            frecuencias = frecuencias.OrderBy(f => f.diaSemana).ThenBy(f => f.horaSalida).ToList();
        }
    }

    public partial class FrecuenciaRuta
    {
        [BsonIgnore]
        public string DiaTexto => Vuelo.NombreDia(diaSemana);

        [BsonIgnore]
        public string HorarioTexto => Vuelo.Hora(horaSalida) + " - " + Vuelo.Hora(horaLlegada);

        // Misma frecuencia (dia y horario) que otra
        public bool MismoHorario(FrecuenciaRuta otra)
        {
            return diaSemana == otra.diaSemana && Vuelo.Hora(horaSalida) == Vuelo.Hora(otra.horaSalida) && Vuelo.Hora(horaLlegada) == Vuelo.Hora(otra.horaLlegada);
        }
    }
}
