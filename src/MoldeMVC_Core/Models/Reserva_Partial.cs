using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;

namespace MoldeMVC_Core.Models
{
    [ModelMetadataType(typeof(ReservaMetadata))]
    public partial class Reserva
    {
    }

    public class ReservaMetadata
    {
        [Display(Name = "Código de reserva")]
        public string? CodigoReserva { get; set; }

        [Display(Name = "Fecha de creación")]
        [DataType(DataType.DateTime)]
        public DateTime FechaCreacion { get; set; }

        [Display(Name = "Fecha de expiración")]
        [DataType(DataType.DateTime)]
        public DateTime? FechaExpiracion { get; set; }

        [Display(Name = "Estado de la reserva")]
        [Required(ErrorMessage = "El estado es obligatorio.")]
        public string Estado { get; set; } = null!;
    }
}