using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using MongoDB.Bson.Serialization.Attributes;

namespace MoldeMVC_Core.Models
{
    // 1. Metadata primero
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

    // 2. Lógica de negocio de Asiento y Aeronave a continuación
    public partial class Asiento
    {
        [BsonIgnore]
        public string Estado { get; set; } = "disponible";

        public string GridClass => "seat-" + Codigo.ToLower();
    }

    public partial class Aeronave
    {
        // DP-11: los siete asientos de toda aeronave VIP (no existe 1I por la puerta de acceso)
        public static List<Asiento> AsientosEstandar()
        {
            return new List<Asiento>
            {
                new Asiento { NumeroAsiento = 1, Codigo = "1D", Fila = 1, Lado = "D", Ubicacion = "Fila 1, lado derecho, ventanilla (junto a la cabina de mando)" },
                new Asiento { NumeroAsiento = 2, Codigo = "2D", Fila = 2, Lado = "D", Ubicacion = "Fila 2, lado derecho, ventanilla" },
                new Asiento { NumeroAsiento = 3, Codigo = "2I", Fila = 2, Lado = "I", Ubicacion = "Fila 2, lado izquierdo, ventanilla (después de la puerta)" },
                new Asiento { NumeroAsiento = 4, Codigo = "3D", Fila = 3, Lado = "D", Ubicacion = "Fila 3, lado derecho, ventanilla" },
                new Asiento { NumeroAsiento = 5, Codigo = "3I", Fila = 3, Lado = "I", Ubicacion = "Fila 3, lado izquierdo, ventanilla" },
                new Asiento { NumeroAsiento = 6, Codigo = "4D", Fila = 4, Lado = "D", Ubicacion = "Fila 4, lado derecho, ventanilla (junto al baño)" },
                new Asiento { NumeroAsiento = 7, Codigo = "4I", Fila = 4, Lado = "I", Ubicacion = "Fila 4, lado izquierdo, ventanilla" }
            };
        }
    }
}