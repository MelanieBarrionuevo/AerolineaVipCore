using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace MoldeMVC_Core.Models
{
    // ======================================================================
    // Clase parcial de Vuelo: VALIDACIONES de los datos
    // [ModelMetadataType] + clase de metadatos con las Data Annotations
    // (y las reglas entre varios campos con IValidatableObject).
    // Los calculos de la logica de negocio estan en Vuelo_Calculos.cs
    // ======================================================================
    [ModelMetadataType(typeof(VueloMetadata))]
    public partial class Vuelo
    {
    }

    [ModelMetadataType(typeof(FrecuenciaVueloMetadata))]
    public partial class FrecuenciaVuelo
    {
    }

    public class VueloMetadata
    {
        [Display(Name = "Fecha de operación")]
        [Required(ErrorMessage = "La fecha es obligatoria.")]
        [DataType(DataType.Date)]
        public DateTime fechaOperacion { get; set; }

        [Display(Name = "Estado")]
        [Required(ErrorMessage = "Seleccione el estado.")]
        public string estado { get; set; } = default!;

        [Display(Name = "Frecuencia")]
        public FrecuenciaVuelo frecuencia { get; set; } = default!;

        [Display(Name = "Aeronave")]
        public AeronaveVuelo? aeronave { get; set; }
    }

    public class FrecuenciaVueloMetadata
    {
        [Display(Name = "Frecuencia (ruta, día y horario)")]
        [Range(1, int.MaxValue, ErrorMessage = "Seleccione una frecuencia.")]
        public int idSql { get; set; }
    }
}
