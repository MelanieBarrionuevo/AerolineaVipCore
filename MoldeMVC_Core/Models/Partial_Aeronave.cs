using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace MoldeMVC_Core.Models
{
    // ======================================================================
    // Clase parcial de Aeronave: VALIDACIONES de los datos
    // [ModelMetadataType] + clase de metadatos con las Data Annotations
    // (y las reglas entre varios campos con IValidatableObject).
    // Los calculos de la logica de negocio estan en Aeronave_Calculos.cs
    // ======================================================================
    [ModelMetadataType(typeof(AeronaveMetadata))]
    public partial class Aeronave : IValidatableObject
    {
        // RT-01: maximo 7 asientos, sin numeros ni codigos repetidos
        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (asientos == null || asientos.Count == 0 || asientos.Count > 7)
            {
                yield return new ValidationResult("La aeronave debe tener entre 1 y 7 asientos (RT-01).");
                yield break;
            }
            if (asientos.GroupBy(a => a.numeroAsiento).Any(g => g.Count() > 1))
            {
                yield return new ValidationResult("Hay números de asiento repetidos.");
            }
            if (asientos.GroupBy(a => (a.codigo ?? "").ToUpper()).Any(g => g.Count() > 1))
            {
                yield return new ValidationResult("Hay códigos de asiento repetidos.");
            }
        }
    }

    [ModelMetadataType(typeof(ModeloAeronaveMetadata))]
    public partial class ModeloAeronave
    {
    }

    [ModelMetadataType(typeof(AsientoAeronaveMetadata))]
    public partial class AsientoAeronave
    {
    }

    public class AeronaveMetadata
    {
        [Display(Name = "Matrícula")]
        [Required(ErrorMessage = "La matrícula es obligatoria.")]
        [StringLength(20, ErrorMessage = "El campo {0} admite máximo {1} caracteres.")]
        public string matricula { get; set; } = default!;

        [Display(Name = "Estado")]
        [Required(ErrorMessage = "Seleccione el estado.")]
        public string estado { get; set; } = default!;
    }

    public class ModeloAeronaveMetadata
    {
        [Display(Name = "Fabricante")]
        [Required(ErrorMessage = "El fabricante es obligatorio.")]
        [StringLength(60, ErrorMessage = "El campo {0} admite máximo {1} caracteres.")]
        public string fabricante { get; set; } = default!;

        [Display(Name = "Modelo")]
        [Required(ErrorMessage = "El modelo es obligatorio.")]
        [StringLength(60, ErrorMessage = "El campo {0} admite máximo {1} caracteres.")]
        public string nombre { get; set; } = default!;

        [Display(Name = "Capacidad")]
        public int capacidadAsientos { get; set; }
    }

    public class AsientoAeronaveMetadata
    {
        [Display(Name = "N.º")]
        [Range(1, 7, ErrorMessage = "El número de asiento va de 1 a 7 (RT-01).")]
        public int numeroAsiento { get; set; }

        [Display(Name = "Código")]
        [Required(ErrorMessage = "El código del asiento es obligatorio.")]
        [StringLength(5, ErrorMessage = "El campo {0} admite máximo {1} caracteres.")]
        public string codigo { get; set; } = default!;

        [Display(Name = "Fila")]
        [Range(1, 10, ErrorMessage = "La fila va de 1 a 10.")]
        public int fila { get; set; }

        [Display(Name = "Lado")]
        [Required(ErrorMessage = "El lado es obligatorio.")]
        [RegularExpression("^[DI]$", ErrorMessage = "El lado es D (derecho) o I (izquierdo).")]
        public string lado { get; set; } = default!;

        [Display(Name = "Ubicación")]
        [Required(ErrorMessage = "La ubicación es obligatoria.")]
        [StringLength(150, ErrorMessage = "El campo {0} admite máximo {1} caracteres.")]
        public string ubicacion { get; set; } = default!;
    }
}
