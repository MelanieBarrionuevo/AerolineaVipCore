using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace MoldeMVC_Core.Models
{
    // ======================================================================
    // Clase parcial de Catalogo: VALIDACIONES de los datos
    // [ModelMetadataType] + clase de metadatos con las Data Annotations
    // (y las reglas entre varios campos con IValidatableObject).
    // Los calculos de la logica de negocio estan en Catalogo_Calculos.cs
    // ======================================================================
    [ModelMetadataType(typeof(CatalogoMetadata))]
    public partial class Catalogo : IValidatableObject
    {
        // Reglas que dependen de varios campos
        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (!Tipos.Contains(tipo))
            {
                yield return new ValidationResult("Seleccione un tipo válido.", new[] { nameof(tipo) });
            }
            if (tipo == "EstadoAsignacion" && ocupaInventario == null)
            {
                yield return new ValidationResult("Indique si el estado ocupa asiento.", new[] { nameof(ocupaInventario) });
            }
            if (tipo == "MarcaTarjeta" && (longitudNumero == null || longitudCodigoSeguridad == null || string.IsNullOrWhiteSpace(prefijosReferencia)))
            {
                yield return new ValidationResult("Una marca de tarjeta necesita longitud del número, longitud del código y prefijos.");
            }
        }
    }

    public class CatalogoMetadata
    {
        [Display(Name = "Tipo")]
        [Required(ErrorMessage = "Seleccione el tipo.")]
        public string tipo { get; set; } = default!;

        [Display(Name = "Código")]
        [Required(ErrorMessage = "El código es obligatorio.")]
        [RegularExpression("^[A-Za-z0-9_]+$", ErrorMessage = "Use letras, números y guion bajo (ej. EN_MANTENIMIENTO).")]
        [StringLength(30, ErrorMessage = "El campo {0} admite máximo {1} caracteres.")]
        public string codigo { get; set; } = default!;

        [Display(Name = "Descripción")]
        [Required(ErrorMessage = "La descripción es obligatoria.")]
        [StringLength(150, ErrorMessage = "El campo {0} admite máximo {1} caracteres.")]
        public string descripcion { get; set; } = default!;

        [Display(Name = "Ocupa asiento (EstadoAsignacion)")]
        public bool? ocupaInventario { get; set; }

        [Display(Name = "Estado visual (EstadoAsignacion)")]
        public string? estadoVisual { get; set; }

        [Display(Name = "Activo (MetodoPago)")]
        public bool? activo { get; set; }

        [Display(Name = "Activa (MarcaTarjeta)")]
        public bool? activa { get; set; }

        [Display(Name = "Longitud del número (MarcaTarjeta)")]
        [Range(12, 19, ErrorMessage = "La longitud va de 12 a 19 dígitos.")]
        public int? longitudNumero { get; set; }

        [Display(Name = "Longitud del código de seguridad (MarcaTarjeta)")]
        [Range(3, 4, ErrorMessage = "El código de seguridad tiene 3 o 4 dígitos.")]
        public int? longitudCodigoSeguridad { get; set; }

        [Display(Name = "Prefijos (MarcaTarjeta, ej. 51-55, 2221-2720)")]
        [StringLength(60, ErrorMessage = "El campo {0} admite máximo {1} caracteres.")]
        public string? prefijosReferencia { get; set; }

        [Display(Name = "Logo (MarcaTarjeta)")]
        [StringLength(150, ErrorMessage = "El campo {0} admite máximo {1} caracteres.")]
        public string? rutaLogo { get; set; }
    }
}
