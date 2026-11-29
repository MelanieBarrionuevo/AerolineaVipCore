using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace MoldeMVC_Core.Models
{
    // ======================================================================
    // Clase parcial de Itinerario: VALIDACIONES de los datos
    // [ModelMetadataType] + clase de metadatos con las Data Annotations
    // (y las reglas entre varios campos con IValidatableObject).
    // Los calculos de la logica de negocio estan en Itinerario_Calculos.cs
    // ======================================================================
    [ModelMetadataType(typeof(ItinerarioMetadata))]
    public partial class Itinerario : IValidatableObject
    {
        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (tramos == null || tramos.Count == 0)
            {
                yield return new ValidationResult("Agregue al menos un tramo.");
                yield break;
            }
            if (tramos.GroupBy(t => t.orden).Any(g => g.Count() > 1))
            {
                yield return new ValidationResult("Hay dos tramos con el mismo orden.");
            }
            if (tramos.GroupBy(t => t.vueloId).Any(g => g.Count() > 1))
            {
                yield return new ValidationResult("Hay un vuelo repetido en los tramos.");
            }
        }
    }

    [ModelMetadataType(typeof(TramoItinerarioMetadata))]
    public partial class TramoItinerario
    {
    }

    public class ItinerarioMetadata
    {
        [Display(Name = "Referencia")]
        [Required(ErrorMessage = "La referencia es obligatoria.")]
        [StringLength(20, ErrorMessage = "El campo {0} admite máximo {1} caracteres.")]
        public string referencia { get; set; } = default!;

        [Display(Name = "Nombre")]
        [Required(ErrorMessage = "El nombre es obligatorio.")]
        [StringLength(150, ErrorMessage = "El campo {0} admite máximo {1} caracteres.")]
        public string nombre { get; set; } = default!;

        [Display(Name = "Estado")]
        [Required(ErrorMessage = "Seleccione el estado.")]
        public string estado { get; set; } = default!;
    }

    public class TramoItinerarioMetadata
    {
        [Display(Name = "Orden")]
        [Range(1, 20, ErrorMessage = "El orden va de 1 a 20.")]
        public int orden { get; set; }

        [Display(Name = "Vuelo")]
        [Required(ErrorMessage = "Seleccione el vuelo del tramo.")]
        public string vueloId { get; set; } = default!;
    }
}
