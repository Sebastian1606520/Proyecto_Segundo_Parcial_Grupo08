using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;

namespace MoldeMVC_Core.Models
{
    [ModelMetadataType(typeof(PasajeroMetadata))]
    public partial class Pasajero
    {
    }

    [ModelMetadataType(typeof(TipoDocumentoMetadata))]
    public partial class TipoDocumento
    {
    }

    public class PasajeroMetadata
    {
        [Display(Name = "Número de documento")]
        [Required(ErrorMessage = "El número de documento es obligatorio.")]
        [StringLength(20, MinimumLength = 5, ErrorMessage = "El documento debe tener entre 5 y 20 caracteres.")]
        public string NumeroDocumento { get; set; } = null!;

        [Display(Name = "Nombres")]
        [Required(ErrorMessage = "Los nombres son obligatorios.")]
        [StringLength(100)]
        public string Nombres { get; set; } = null!;

        [Display(Name = "Apellidos")]
        [Required(ErrorMessage = "Los apellidos son obligatorios.")]
        [StringLength(100)]
        public string Apellidos { get; set; } = null!;

        [Display(Name = "Fecha de nacimiento")]
        [DataType(DataType.Date)]
        public DateTime? FechaNacimiento { get; set; }

        [Display(Name = "Correo")]
        [EmailAddress(ErrorMessage = "El correo no tiene un formato válido.")]
        public string? Correo { get; set; }

        [Display(Name = "Teléfono")]
        [RegularExpression(@"^[0-9+ ]{7,20}$", ErrorMessage = "El teléfono solo admite números, + y espacios.")]
        public string? Telefono { get; set; }
    }

    public class TipoDocumentoMetadata
    {
        [Display(Name = "Tipo de documento")]
        [Required(ErrorMessage = "Seleccione el tipo de documento.")]
        public string Codigo { get; set; } = null!;
    }
}