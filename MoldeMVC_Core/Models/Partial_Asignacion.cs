using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace MoldeMVC_Core.Models
{
    // ======================================================================
    // Clase parcial de Asignacion: VALIDACIONES de los datos
    // [ModelMetadataType] + clase de metadatos con las Data Annotations
    // (y las reglas entre varios campos con IValidatableObject).
    // Los calculos de la logica de negocio estan en Asignacion_Calculos.cs
    // ======================================================================
    [ModelMetadataType(typeof(AsignacionMetadata))]
    public partial class Asignacion
    {
    }

    public class AsignacionMetadata
    {
        [Display(Name = "Reserva")]
        [Required(ErrorMessage = "Seleccione la reserva.")]
        public string reservaId { get; set; } = default!;

        [Display(Name = "Pasajero")]
        [Required(ErrorMessage = "Seleccione el pasajero.")]
        public string pasajeroId { get; set; } = default!;

        [Display(Name = "Vuelo")]
        [Required(ErrorMessage = "Seleccione el vuelo.")]
        public string vueloId { get; set; } = default!;

        [Display(Name = "Asiento")]
        [Range(1, 7, ErrorMessage = "El asiento va de 1 a 7 (RT-01).")]
        public int numeroAsiento { get; set; }

        [Display(Name = "Importe (USD)")]
        [Range(typeof(decimal), "0", "100000", ErrorMessage = "El importe debe estar entre 0 y 100000.")]
        public decimal importeTramo { get; set; }

        [Display(Name = "Estado")]
        [Required(ErrorMessage = "Seleccione el estado.")]
        public string estado { get; set; } = default!;

        [Display(Name = "Fecha de asignación")]
        public DateTime fechaAsignacion { get; set; }
    }
}
