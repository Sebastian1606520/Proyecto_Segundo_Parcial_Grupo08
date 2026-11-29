using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;

namespace MoldeMVC_Core.Models
{
    [ModelMetadataType(typeof(RutaMetadata))]
    public partial class Ruta
    {
    }

    public class RutaMetadata
    {
        [Display(Name = "Tarifa referencial (USD)")]
        [Range(0, 100000, ErrorMessage = "La tarifa no puede ser negativa.")]
        public decimal TarifaReferencial { get; set; }

        [Display(Name = "Activa")]
        public bool Activa { get; set; }
    }
}