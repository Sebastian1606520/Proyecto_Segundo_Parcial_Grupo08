using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;

namespace MoldeMVC_Core.Models
{
    [ModelMetadataType(typeof(AeronaveMetadata))]
    public partial class Aeronave
    {
    }

    public class AeronaveMetadata
    {
        [Display(Name = "Matrícula")]
        [Required(ErrorMessage = "La matrícula es obligatoria.")]
        [StringLength(15, ErrorMessage = "La matrícula admite hasta 15 caracteres.")]
        public string Matricula { get; set; } = null!;

        [Display(Name = "Estado")]
        [Required(ErrorMessage = "Seleccione el estado.")]
        public string Estado { get; set; } = null!;
    }
}