using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using MoldeMVC_Core.Utilitario.Validaciones;

namespace MoldeMVC_Core.Models
{
    public partial class Pasajero
    {
        private static readonly Regex SoloLetras = new(@"^[A-Za-zÁÉÍÓÚáéíóúÑñÜü ]{1,100}$");

        public string NombreCompleto => (Nombres + " " + Apellidos).Trim();

        public string DocumentoTexto => TipoDocumento.Codigo + " " + NumeroDocumento;

        // Cédula: módulo 10 · Pasaporte: 5 a 20 letras o números
        public bool EsDocumentoValido()
        {
            string doc = (NumeroDocumento ?? "").Trim();
            if (TipoDocumento.Codigo == "CEDULA") return Cedula.EsValida(doc);
            if (TipoDocumento.Codigo == "PASAPORTE") return doc.Length >= 5 && doc.Length <= 20 && doc.All(char.IsLetterOrDigit);
            return false;
        }

        // Normaliza los datos y devuelve el primer error encontrado, o null si todo está bien (pantalla 9)
        public string? ValidarDatosCompletos(int numeroPasajero)
        {
            string prefijo = "Pasajero " + numeroPasajero + ": ";

            NumeroDocumento = (NumeroDocumento ?? "").Trim().ToUpper();
            Nombres = (Nombres ?? "").Trim();
            Apellidos = (Apellidos ?? "").Trim();
            Correo = string.IsNullOrWhiteSpace(Correo) ? null : Correo.Trim();
            Telefono = string.IsNullOrWhiteSpace(Telefono) ? null : Telefono.Trim();

            if (TipoDocumento.Codigo != "CEDULA" && TipoDocumento.Codigo != "PASAPORTE")
                return prefijo + "seleccione el tipo de documento.";

            if (!EsDocumentoValido())
            {
                return TipoDocumento.Codigo == "CEDULA"
                    ? prefijo + "la cédula ingresada no es válida."
                    : prefijo + "el pasaporte debe tener entre 5 y 20 letras o números.";
            }

            if (!SoloLetras.IsMatch(Nombres))
                return prefijo + "los nombres son obligatorios y solo admiten letras y espacios.";
            if (!SoloLetras.IsMatch(Apellidos))
                return prefijo + "los apellidos son obligatorios y solo admiten letras y espacios.";

            if (FechaNacimiento.HasValue && (FechaNacimiento.Value.Year < 1900 || FechaNacimiento.Value.Date > DateTime.Today))
                return prefijo + "la fecha de nacimiento no puede ser futura ni anterior a 1900.";

            if (Correo != null && (Correo.Length > 256 || !new EmailAddressAttribute().IsValid(Correo)))
                return prefijo + "el correo electrónico debe contener un formato válido (ejemplo@correo.com).";

            if (Telefono != null && !Regex.IsMatch(Telefono, @"^[0-9 +]{1,20}$"))
                return prefijo + "el teléfono solo admite dígitos, espacios y «+» (máximo 20).";

            return null;
        }
    }
}