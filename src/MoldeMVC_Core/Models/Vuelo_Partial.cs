using Microsoft.AspNetCore.Mvc;
using System.ComponentModel.DataAnnotations;

namespace MoldeMVC_Core.Models
{
    [ModelMetadataType(typeof(VueloMetadata))]
    public partial class Vuelo
    {
    }

    public class VueloMetadata
    {
        [Display(Name = "Fecha de operación")]
        [Required(ErrorMessage = "La fecha de operación es obligatoria.")]
        [DataType(DataType.Date)]
        public DateTime FechaOperacion { get; set; }

        [Display(Name = "Estado del vuelo")]
        [Required(ErrorMessage = "Seleccione el estado.")]
        public string Estado { get; set; } = null!;
    }
}