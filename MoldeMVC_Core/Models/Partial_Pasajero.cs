using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace MoldeMVC_Core.Models
{
    // ======================================================================
    // Clase parcial de Pasajero: VALIDACIONES de los datos
    // [ModelMetadataType] + clase de metadatos con las Data Annotations
    // (y las reglas entre varios campos con IValidatableObject).
    // Los calculos de la logica de negocio estan en Pasajero_Calculos.cs
    // ======================================================================
    [ModelMetadataType(typeof(PasajeroMetadata))]
    public partial class Pasajero : IValidatableObject
    {
        // RF-024: reglas del documento y de la fecha de nacimiento
        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            var numero = (numeroDocumento ?? "").Trim();
            if (tipoDocumento?.codigo == "CEDULA" && !System.Text.RegularExpressions.Regex.IsMatch(numero, "^[0-9]{10}$"))
            {
                yield return new ValidationResult("La cédula debe tener 10 dígitos.", new[] { nameof(numeroDocumento) });
            }
            if (tipoDocumento?.codigo == "PASAPORTE" && !System.Text.RegularExpressions.Regex.IsMatch(numero, "^[A-Za-z0-9]{5,20}$"))
            {
                yield return new ValidationResult("El pasaporte debe tener de 5 a 20 letras o números.", new[] { nameof(numeroDocumento) });
            }
            if (fechaNacimiento != null && fechaNacimiento.Value.Date > DateTime.Today)
            {
                yield return new ValidationResult("La fecha de nacimiento no puede ser futura.", new[] { nameof(fechaNacimiento) });
            }
        }
    }

    [ModelMetadataType(typeof(TipoDocumentoMetadata))]
    public partial class TipoDocumento
    {
    }

    public class PasajeroMetadata
    {
        [Display(Name = "Tipo de documento")]
        public TipoDocumento tipoDocumento { get; set; } = default!;

        [Display(Name = "Número de documento")]
        [Required(ErrorMessage = "El número de documento es obligatorio.")]
        [StringLength(20, ErrorMessage = "El campo {0} admite máximo {1} caracteres.")]
        public string numeroDocumento { get; set; } = default!;

        [Display(Name = "Nombres")]
        [Required(ErrorMessage = "Los nombres son obligatorios.")]
        [StringLength(80, ErrorMessage = "El campo {0} admite máximo {1} caracteres.")]
        public string nombres { get; set; } = default!;

        [Display(Name = "Apellidos")]
        [Required(ErrorMessage = "Los apellidos son obligatorios.")]
        [StringLength(80, ErrorMessage = "El campo {0} admite máximo {1} caracteres.")]
        public string apellidos { get; set; } = default!;

        [Display(Name = "Fecha de nacimiento")]
        [DataType(DataType.Date)]
        public DateTime? fechaNacimiento { get; set; }

        [Display(Name = "Correo")]
        [EmailAddress(ErrorMessage = "El correo no tiene un formato válido.")]
        [StringLength(120, ErrorMessage = "El campo {0} admite máximo {1} caracteres.")]
        public string? correo { get; set; }

        [Display(Name = "Teléfono")]
        [StringLength(20, ErrorMessage = "El campo {0} admite máximo {1} caracteres.")]
        public string? telefono { get; set; }

        [Display(Name = "Fecha de registro")]
        public DateTime fechaRegistro { get; set; }
    }

    public class TipoDocumentoMetadata
    {
        [Display(Name = "Tipo de documento")]
        [Required(ErrorMessage = "Seleccione el tipo de documento.")]
        public string codigo { get; set; } = default!;
    }
}
