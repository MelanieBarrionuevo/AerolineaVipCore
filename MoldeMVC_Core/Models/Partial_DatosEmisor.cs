using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace MoldeMVC_Core.Models
{
    // ======================================================================
    // Clase parcial de DatosEmisor: VALIDACIONES de los datos
    // [ModelMetadataType] + clase de metadatos con las Data Annotations
    // (y las reglas entre varios campos con IValidatableObject).
    // Los calculos de la logica de negocio estan en DatosEmisor_Calculos.cs
    // ======================================================================
    [ModelMetadataType(typeof(DatosEmisorMetadata))]
    public partial class DatosEmisor
    {
    }

    public class DatosEmisorMetadata
    {
        [Display(Name = "Nombre comercial")]
        [Required(ErrorMessage = "El nombre comercial es obligatorio.")]
        [StringLength(120, ErrorMessage = "El campo {0} admite máximo {1} caracteres.")]
        public string nombreComercial { get; set; } = default!;

        [Display(Name = "Identificación")]
        [Required(ErrorMessage = "La identificación es obligatoria.")]
        [StringLength(60, ErrorMessage = "El campo {0} admite máximo {1} caracteres.")]
        public string identificacion { get; set; } = default!;

        [Display(Name = "Dirección")]
        [Required(ErrorMessage = "La dirección es obligatoria.")]
        [StringLength(150, ErrorMessage = "El campo {0} admite máximo {1} caracteres.")]
        public string direccion { get; set; } = default!;

        [Display(Name = "Teléfono")]
        [StringLength(20, ErrorMessage = "El campo {0} admite máximo {1} caracteres.")]
        public string? telefono { get; set; }

        [Display(Name = "Correo")]
        [EmailAddress(ErrorMessage = "El correo no tiene un formato válido.")]
        [StringLength(120, ErrorMessage = "El campo {0} admite máximo {1} caracteres.")]
        public string? correo { get; set; }

        [Display(Name = "Leyenda del comprobante")]
        [Required(ErrorMessage = "La leyenda es obligatoria.")]
        [StringLength(300, ErrorMessage = "El campo {0} admite máximo {1} caracteres.")]
        public string leyendaComprobante { get; set; } = default!;
    }
}
