using Microsoft.AspNetCore.Mvc;
using MoldeMVC_Core.Controllers;
using MoldeMVC_Core.Models;
using MoldeMVC_Core.Pruebas.Infraestructura;

namespace MoldeMVC_Core.Pruebas.Funcionales
{
    // MOD-02 / MOD-03: búsqueda de vuelos, días de operación, horarios e itinerario a Galápagos
    [Collection("Mongo")]
    public class CP005_008_Busqueda
    {
        private readonly EntornoMongo E;
        private DatosPrueba D => E.Datos;
        public CP005_008_Busqueda(EntornoMongo entorno) { E = entorno; }

        private async Task<IActionResult> BuscarAsync(string origen, string destino, DateTime fecha)
        {
            var c = await E.ControladorAsync<VueloController>(Usuarios.Pasajero);
            return await c.Resultados(D.Aeropuertos[origen].Id, D.Aeropuertos[destino].Id, fecha, 1);
        }

        private static List<Vuelo> Vuelos(IActionResult resultado) =>
            Assert.IsAssignableFrom<List<Vuelo>>(Assert.IsType<ViewResult>(resultado).Model);

        // CP-005 (RF-009) Búsqueda por origen, destino y fecha: se muestran los vuelos coincidentes
        [Fact]
        [Trait("Caso", "CP-005")]
        public async Task CP005_BusquedaPorOrigenDestinoYFecha()
        {
            DateTime martes = DatosPrueba.FechaLibre(DayOfWeek.Tuesday);
            Vuelo noche = await D.CrearVueloAsync(DatosPrueba.UioGyeMartes1900, martes, "AV-01");
            Vuelo manana = await D.CrearVueloAsync(DatosPrueba.UioGyeMartes0900, martes, "AV-02");
            await D.CrearVueloAsync(DatosPrueba.GyeUioMartes1400, martes, "AV-02");   // mismo día, otro sentido

            List<Vuelo> encontrados = Vuelos(await BuscarAsync("UIO", "GYE", martes));

            Assert.Equal(new[] { manana.Id, noche.Id }, encontrados.Select(v => v.Id));   // ordenados por hora
            Assert.All(encontrados, v =>
            {
                Assert.Equal("UIO", v.CodigoOrigen);
                Assert.Equal("GYE", v.CodigoDestino);
                Assert.Equal(martes.Date, v.FechaOperacion.Date);
            });
        }

        // CP-006 (RF-011) Día de operación no válido: no se presenta como programado un vuelo no autorizado
        [Fact]
        [Trait("Caso", "CP-006")]
        public async Task CP006_DiaDeOperacionNoValido()
        {
            DateTime martes = DatosPrueba.FechaLibre(DayOfWeek.Tuesday);
            DateTime miercoles = DatosPrueba.FechaLibre(DayOfWeek.Wednesday);
            DateTime domingo = DatosPrueba.FechaLibre(DayOfWeek.Sunday);
            await D.CrearVueloAsync(DatosPrueba.UioGyeMartes0900, martes);

            // Galápagos fuera de domingo
            var galapagos = await E.ControladorAsync<VueloController>(Usuarios.Pasajero);
            var r1 = await galapagos.Resultados(D.Aeropuertos["UIO"].Id, D.Aeropuertos["GPS"].Id, martes, 1);
            Assert.Equal("Buscar", Assert.IsType<RedirectToActionResult>(r1).ActionName);
            Assert.Equal("La ruta con escala técnica Quito – Galápagos opera exclusivamente los domingos.", Flujo.Mensaje(galapagos, "Error"));

            // Vuelo directo en domingo
            var directo = await E.ControladorAsync<VueloController>(Usuarios.Pasajero);
            var r2 = await directo.Resultados(D.Aeropuertos["UIO"].Id, D.Aeropuertos["GYE"].Id, domingo, 1);
            Assert.Equal("Buscar", Assert.IsType<RedirectToActionResult>(r2).ActionName);
            Assert.Equal("Los vuelos directos operan de lunes a sábado. Los domingos están reservados para Galápagos.", Flujo.Mensaje(directo, "Error"));

            // Quito – Guayaquil un miércoles: no se puede programar y la búsqueda no muestra vuelos
            var admin = await E.ControladorAsync<VueloController>(Usuarios.Administrador);
            Assert.IsType<ViewResult>(await admin.Create(DatosPrueba.UioGyeMartes0900, miercoles, null, "PROGRAMADO"));
            Assert.Empty(Vuelos(await BuscarAsync("UIO", "GYE", miercoles)));
        }

        // CP-007 (RF-010, RF-012) Verificación de horarios: hora correcta y origen/destino del sentido consultado
        [Fact]
        [Trait("Caso", "CP-007")]
        public async Task CP007_VerificacionDeHorarios()
        {
            DateTime sabado = DatosPrueba.FechaLibre(DayOfWeek.Saturday);
            Vuelo ida = await D.CrearVueloAsync(DatosPrueba.UioGyeSabado0900, sabado);
            Vuelo vuelta = await D.CrearVueloAsync(DatosPrueba.GyeUioSabado1400, sabado);

            Vuelo v1 = Assert.Single(Vuelos(await BuscarAsync("UIO", "GYE", sabado)));
            Assert.Equal(ida.Id, v1.Id);
            Assert.Equal(new TimeSpan(9, 0, 0), v1.HoraSalida);
            Assert.Equal(new TimeSpan(10, 0, 0), v1.HoraLlegada);
            Assert.Equal("Quito", v1.CiudadOrigen);
            Assert.Equal("Guayaquil", v1.CiudadDestino);

            Vuelo v2 = Assert.Single(Vuelos(await BuscarAsync("GYE", "UIO", sabado)));
            Assert.Equal(vuelta.Id, v2.Id);
            Assert.Equal(new TimeSpan(14, 0, 0), v2.HoraSalida);
            Assert.Equal(new TimeSpan(15, 0, 0), v2.HoraLlegada);
            Assert.Equal("Guayaquil", v2.CiudadOrigen);
            Assert.Equal("Quito", v2.CiudadDestino);
        }

        // CP-008 (RF-013, RF-052) Viaje a Galápagos con escala: los cuatro tramos en el orden correcto
        [Fact]
        [Trait("Caso", "CP-008")]
        public async Task CP008_ViajeAGalapagosConEscala()
        {
            DateTime domingo = DatosPrueba.FechaLibre(DayOfWeek.Sunday);
            // Se insertan desordenados a propósito
            await D.CrearVueloAsync(DatosPrueba.GyeUioDomingo1800, domingo);
            await D.CrearVueloAsync(DatosPrueba.GyeGpsDomingo1100, domingo);
            await D.CrearVueloAsync(DatosPrueba.GpsGyeDomingo1500, domingo);
            await D.CrearVueloAsync(DatosPrueba.UioGyeDomingo0900, domingo);

            List<Vuelo> ida = Vuelos(await BuscarAsync("UIO", "GPS", domingo));
            List<Vuelo> vuelta = Vuelos(await BuscarAsync("GPS", "UIO", domingo));
            List<Vuelo> cuatro = ida.Concat(vuelta).ToList();

            Assert.Equal(new[] { "UIO-GYE", "GYE-GPS", "GPS-GYE", "GYE-UIO" }, cuatro.Select(v => v.CodigoOrigen + "-" + v.CodigoDestino));
            for (int i = 0; i < cuatro.Count - 1; i++)
            {
                Assert.Equal(cuatro[i].CodigoDestino, cuatro[i + 1].CodigoOrigen);   // continuidad
                Assert.True(cuatro[i].Llegada <= cuatro[i + 1].Salida);              // orden horario
            }
            Assert.Empty(Vuelo.BuscarConflictos(cuatro));   // la misma aeronave cumple el tiempo en tierra
        }
    }
}
