using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc;

namespace MoldeMVC_Core.Models
{
    // Validaciones y nombres para las vistas (la clase Aeropuerto solo tiene los campos de la colección)
    [ModelMetadataType(typeof(AeropuertoMetadata))]
    public partial class Aeropuerto
    {
    }

    public class AeropuertoMetadata
    {
        [Display(Name = "Código IATA")]
        [Required(ErrorMessage = "El código IATA es obligatorio.")]
        [RegularExpression("^[A-Z]{3}$", ErrorMessage = "El código IATA son 3 letras mayúsculas.")]
        public string CodigoIATA { get; set; } = null!;

        [Display(Name = "Nombre")]
        [Required(ErrorMessage = "El nombre es obligatorio.")]
        [StringLength(150)]
        public string Nombre { get; set; } = null!;

        [Display(Name = "Localidad")]
        [Required(ErrorMessage = "La localidad es obligatoria.")]
        [StringLength(100)]
        public string Localidad { get; set; } = null!;

        [Display(Name = "Activo")]
        public bool Activo { get; set; }
    }
}
