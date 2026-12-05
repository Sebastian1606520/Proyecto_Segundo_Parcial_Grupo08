namespace MoldeMVC_Core.Utilitario.Calculos
{
    // MongoDB guarda las fechas en UTC y, al leerlas, las devuelve marcadas como UTC.
    // Las fechas de la aerolínea (hora de Ecuador) se guardan tal cual, marcándolas como UTC
    // con DateTime.SpecifyKind, igual que en el CRUD de vuelos de la clase 9. Así no se mueven 5 horas.
    public static class Fechas
    {
        // Fecha y hora actuales, listas para guardar o comparar en MongoDB
        public static DateTime Ahora => DateTime.SpecifyKind(DateTime.Now, DateTimeKind.Utc);

        // Fecha de hoy (00:00), lista para guardar o comparar en MongoDB
        public static DateTime Hoy => DateTime.SpecifyKind(DateTime.Today, DateTimeKind.Utc);

        // Fecha que llega de un formulario
        public static DateTime ParaMongo(DateTime fecha)
        {
            return DateTime.SpecifyKind(fecha, DateTimeKind.Utc);
        }

        public static DateTime? ParaMongo(DateTime? fecha)
        {
            if (fecha == null) return null;
            return DateTime.SpecifyKind(fecha.Value, DateTimeKind.Utc);
        }
    }
}
