using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace MoldeMVC_Core.Models
{
    // ======================================================================
    // Clase parcial de Ruta: VALIDACIONES de los datos
    // [ModelMetadataType] + clase de metadatos con las Data Annotations
    // (y las reglas entre varios campos con IValidatableObject).
    // Los calculos de la logica de negocio estan en Ruta_Calculos.cs
    // ======================================================================
    [ModelMetadataType(typeof(RutaMetadata))]
    public partial class Ruta : IValidatableObject
    {
        // RT-02: las frecuencias son los dias y horarios autorizados de la ruta
        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (!string.IsNullOrEmpty(origen?.aeropuertoId) && origen.aeropuertoId == destino?.aeropuertoId)
            {
                yield return new ValidationResult("El destino debe ser distinto del origen.", new[] { "destino.aeropuertoId" });
            }
            if (frecuencias == null || frecuencias.Count == 0)
            {
                yield return new ValidationResult("Agregue al menos una frecuencia (día y horario autorizado).");
                yield break;
            }
            foreach (var f in frecuencias.Where(f => f.horaSalida != null && f.horaLlegada != null))
            {
                if (string.CompareOrdinal(Vuelo.Hora(f.horaLlegada), Vuelo.Hora(f.horaSalida)) <= 0)
                {
                    yield return new ValidationResult("El " + Vuelo.NombreDia(f.diaSemana).ToLower() + " " + Vuelo.Hora(f.horaSalida) + ": la llegada debe ser posterior a la salida.");
                }
            }
            foreach (var g in frecuencias.GroupBy(f => new { f.diaSemana, h = Vuelo.Hora(f.horaSalida ?? "") }).Where(g => g.Count() > 1))
            {
                yield return new ValidationResult("Hay dos frecuencias el " + Vuelo.NombreDia(g.Key.diaSemana).ToLower() + " a las " + g.Key.h + ".");
            }
        }
    }

    [ModelMetadataType(typeof(FrecuenciaRutaMetadata))]
    public partial class FrecuenciaRuta
    {
    }

    [ModelMetadataType(typeof(AeropuertoResumenMetadata))]
    public partial class AeropuertoResumen
    {
    }

    public class RutaMetadata
    {
        [Display(Name = "Origen")]
        public AeropuertoResumen origen { get; set; } = default!;

        [Display(Name = "Destino")]
        public AeropuertoResumen destino { get; set; } = default!;

        [Display(Name = "Tarifa referencial (USD)")]
        [Range(typeof(decimal), "0.01", "100000", ErrorMessage = "La tarifa debe estar entre 0.01 y 100000.")]
        public decimal tarifaReferencial { get; set; }

        [Display(Name = "Activa")]
        public bool activa { get; set; }
    }

    public class FrecuenciaRutaMetadata
    {
        [Display(Name = "Día")]
        [Range(1, 7, ErrorMessage = "El día va de 1 (lunes) a 7 (domingo).")]
        public int diaSemana { get; set; }

        [Display(Name = "Hora de salida")]
        [Required(ErrorMessage = "La hora de salida es obligatoria.")]
        [RegularExpression("^([01][0-9]|2[0-3]):[0-5][0-9](:[0-5][0-9])?$", ErrorMessage = "Use el formato HH:mm (ej. 09:00).")]
        public string horaSalida { get; set; } = default!;

        [Display(Name = "Hora de llegada")]
        [Required(ErrorMessage = "La hora de llegada es obligatoria.")]
        [RegularExpression("^([01][0-9]|2[0-3]):[0-5][0-9](:[0-5][0-9])?$", ErrorMessage = "Use el formato HH:mm (ej. 10:00).")]
        public string horaLlegada { get; set; } = default!;
    }

    public class AeropuertoResumenMetadata
    {
        [Display(Name = "Aeropuerto")]
        [Required(ErrorMessage = "Seleccione el aeropuerto.")]
        public string aeropuertoId { get; set; } = default!;
    }
}
