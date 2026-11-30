namespace MoldeMVC_Core.Utilitario.Validaciones
{
    // Validación de la cédula ecuatoriana (algoritmo módulo 10)
    public static class Cedula
    {
        public static bool EsValida(string? cedula)
        {
            if (string.IsNullOrWhiteSpace(cedula) || cedula.Length != 10 || !cedula.All(char.IsDigit))
                return false;

            // Código de provincia: 01 a 24, o 30 para ecuatorianos en el exterior
            int provincia = int.Parse(cedula.Substring(0, 2));
            if ((provincia < 1 || provincia > 24) && provincia != 30)
                return false;

            // Tercer dígito menor a 6 para personas naturales
            if (cedula[2] - '0' >= 6)
                return false;

            int[] coeficientes = { 2, 1, 2, 1, 2, 1, 2, 1, 2 };
            int suma = 0;
            for (int i = 0; i < 9; i++)
            {
                int producto = (cedula[i] - '0') * coeficientes[i];
                suma += producto >= 10 ? producto - 9 : producto;
            }

            int residuo = suma % 10;
            int verificador = residuo == 0 ? 0 : 10 - residuo;
            return verificador == cedula[9] - '0';
        }
    }
}
