using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace MoldeMVC_Core.Models
{
    // ======================================================================
    // Clase parcial de Reserva: VALIDACIONES de los datos
    // [ModelMetadataType] + clase de metadatos con las Data Annotations
    // (y las reglas entre varios campos con IValidatableObject).
    // Los calculos de la logica de negocio estan en Reserva_Calculos.cs
    // ======================================================================
    [ModelMetadataType(typeof(ReservaMetadata))]
    public partial class Reserva
    {
    }

    public class ReservaMetadata
    {
        [Display(Name = "Código")]
        public string? codigoReserva { get; set; }

        [Display(Name = "Titular")]
        [Required(ErrorMessage = "Seleccione el titular.")]
        public string usuarioId { get; set; } = default!;

        [Display(Name = "Fecha de creación")]
        public DateTime fechaCreacion { get; set; }

        [Display(Name = "Expira")]
        [DataType(DataType.DateTime)]
        public DateTime? fechaExpiracion { get; set; }

        [Display(Name = "Estado")]
        [Required(ErrorMessage = "Seleccione el estado.")]
        public string estado { get; set; } = default!;
    }
}
