using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace MoldeMVC_Core.Models
{
    // ======================================================================
    // Clase parcial de Compra: VALIDACIONES de los datos
    // [ModelMetadataType] + clase de metadatos con las Data Annotations
    // (y las reglas entre varios campos con IValidatableObject).
    // Los calculos de la logica de negocio estan en Compra_Calculos.cs
    // ======================================================================
    [ModelMetadataType(typeof(CompraMetadata))]
    public partial class Compra
    {
    }

    [ModelMetadataType(typeof(PagoCompraMetadata))]
    public partial class PagoCompra
    {
    }

    [ModelMetadataType(typeof(ComprobanteCompraMetadata))]
    public partial class ComprobanteCompra
    {
    }

    public class CompraMetadata
    {
        [Display(Name = "Reserva")]
        [Required(ErrorMessage = "Seleccione la reserva.")]
        public string reservaId { get; set; } = default!;

        [Display(Name = "Fecha de compra")]
        public DateTime fechaCompra { get; set; }

        [Display(Name = "Importe")]
        public decimal importe { get; set; }

        [Display(Name = "Moneda")]
        public string moneda { get; set; } = default!;

        [Display(Name = "Estado")]
        [Required(ErrorMessage = "Seleccione el estado.")]
        public string estado { get; set; } = default!;

        [Display(Name = "Clave de idempotencia")]
        public string claveIdempotencia { get; set; } = default!;
    }

    public class PagoCompraMetadata
    {
        [Display(Name = "Resultado simulado")]
        [Required(ErrorMessage = "Seleccione el resultado.")]
        [RegularExpression("^(APROBADO|RECHAZADO)$", ErrorMessage = "El resultado es APROBADO o RECHAZADO.")]
        public string estado { get; set; } = default!;

        [Display(Name = "Método de pago")]
        [Required(ErrorMessage = "Seleccione el método de pago.")]
        public string metodoPago { get; set; } = default!;

        [Display(Name = "Marca de tarjeta")]
        [Required(ErrorMessage = "Seleccione la marca.")]
        public string marcaTarjeta { get; set; } = default!;

        [Display(Name = "Nombre del titular")]
        [Required(ErrorMessage = "El nombre del titular es obligatorio.")]
        [StringLength(100, ErrorMessage = "El campo {0} admite máximo {1} caracteres.")]
        public string? nombreTitular { get; set; }
    }

    public class ComprobanteCompraMetadata
    {
        [Display(Name = "Tipo de comprobante")]
        [Required(ErrorMessage = "Seleccione el tipo.")]
        public string tipo { get; set; } = default!;
    }
}
