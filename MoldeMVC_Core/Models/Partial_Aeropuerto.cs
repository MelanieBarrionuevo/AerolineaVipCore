using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace MoldeMVC_Core.Models
{
    // ======================================================================
    // Clase parcial de Aeropuerto: VALIDACIONES de los datos
    // [ModelMetadataType] + clase de metadatos con las Data Annotations
    // (y las reglas entre varios campos con IValidatableObject).
    // Los calculos de la logica de negocio estan en Aeropuerto_Calculos.cs
    // ======================================================================
    [ModelMetadataType(typeof(AeropuertoMetadata))]
    public partial class Aeropuerto
    {
    }

    public class AeropuertoMetadata
    {
        [Display(Name = "Código IATA")]
        [Required(ErrorMessage = "El código IATA es obligatorio.")]
        [RegularExpression("^[A-Za-z]{3}$", ErrorMessage = "El código IATA son 3 letras (ej. UIO).")]
        public string codigoIATA { get; set; } = default!;

        [Display(Name = "Nombre")]
        [Required(ErrorMessage = "El nombre es obligatorio.")]
        [StringLength(120, ErrorMessage = "El campo {0} admite máximo {1} caracteres.")]
        public string nombre { get; set; } = default!;

        [Display(Name = "Localidad")]
        [Required(ErrorMessage = "La localidad es obligatoria.")]
        [StringLength(80, ErrorMessage = "El campo {0} admite máximo {1} caracteres.")]
        public string localidad { get; set; } = default!;

        [Display(Name = "Activo")]
        public bool activo { get; set; }
    }
}
