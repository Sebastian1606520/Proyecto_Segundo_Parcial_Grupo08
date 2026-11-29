using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;

namespace MoldeMVC_Core.Models
{
    [ModelMetadataType(typeof(CompraMetadata))]
    public partial class Compra
    {
    }

    [ModelMetadataType(typeof(ComprobanteMetadata))]
    public partial class Comprobante
    {
    }

    public class CompraMetadata
    {
        [Display(Name = "Fecha de compra")]
        [DataType(DataType.DateTime)]
        public DateTime FechaCompra { get; set; }

        [Display(Name = "Importe total")]
        [DataType(DataType.Currency)]
        public decimal Importe { get; set; }

        [Display(Name = "Estado de la compra")]
        [Required(ErrorMessage = "El estado de la compra es obligatorio.")]
        public string Estado { get; set; } = null!;
    }

    public class ComprobanteMetadata
    {
        [Display(Name = "Tipo de comprobante")]
        [Required(ErrorMessage = "El tipo de comprobante es obligatorio.")]
        public string Tipo { get; set; } = null!;

        [Display(Name = "Número de comprobante")]
        [Required(ErrorMessage = "El número de comprobante es obligatorio.")]
        public string Numero { get; set; } = null!;

        [Display(Name = "Fecha de emisión")]
        [DataType(DataType.DateTime)]
        public DateTime FechaEmision { get; set; }
    }
}