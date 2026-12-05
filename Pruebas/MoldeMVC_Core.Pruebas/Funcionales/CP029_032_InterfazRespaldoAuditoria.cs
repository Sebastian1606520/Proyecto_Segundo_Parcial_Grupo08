using Microsoft.AspNetCore.Mvc;
using MongoDB.Bson;
using MongoDB.Driver;
using MoldeMVC_Core.Controllers;
using MoldeMVC_Core.Models;
using MoldeMVC_Core.Pruebas.Infraestructura;

namespace MoldeMVC_Core.Pruebas.Funcionales
{
    // CP-029 a CP-031 son pruebas manuales (enunciado 13.4 y 13.5): se ejecutan en el navegador o en MongoDB
    // y su evidencia es la captura de pantalla. Aparecen aquí para que la lista de casos quede completa en el Explorador de pruebas.
    public class CP029_031_Manuales
    {
        private const string Manual = "Prueba manual: seguir los pasos de Pruebas/Matriz_Casos_Prueba.md y adjuntar la captura como evidencia.";

        // CP-029 (RNF-009) Diseño adaptable: inicio, búsqueda, reserva y check-in en escritorio, tablet y móvil
        [Fact(Skip = Manual)]
        [Trait("Caso", "CP-029")]
        public void CP029_DisenoAdaptable() { }

        // CP-030 (RNF-017) Accesibilidad básica: navegación con teclado, etiquetas y mensajes
        [Fact(Skip = Manual)]
        [Trait("Caso", "CP-030")]
        public void CP030_AccesibilidadBasica() { }

        // CP-031 (RNF-013) Restauración de respaldo en un entorno controlado
        [Fact(Skip = Manual)]
        [Trait("Caso", "CP-031")]
        public void CP031_RestauracionDeRespaldo() { }
    }

    [Collection("Mongo")]
    public class CP032_Auditoria
    {
        private readonly EntornoMongo E;
        public CP032_Auditoria(EntornoMongo entorno) { E = entorno; }

        // CP-032 (RF-049) Trazabilidad: una modificación crítica deja un evento con actor, fecha, operación y resultado.
        // Resultado esperado en esta entrega: ROJO. RF-049 (colección de auditoría) no está implementado y
        // la base del proyecto no se puede modificar para agregar esa colección.
        [Fact]
        [Trait("Caso", "CP-032")]
        public async Task CP032_Trazabilidad()
        {
            Vuelo vuelo = await E.Datos.CrearVueloAsync(DatosPrueba.UioGyeSabado0900, DatosPrueba.FechaLibre(DayOfWeek.Saturday), "AV-01");
            var admin = await E.ControladorAsync<VueloController>(Usuarios.Administrador);
            Assert.IsType<RedirectToActionResult>(await admin.Edit(vuelo.Id!, E.Datos.Aeronaves["AV-01"].Id, "CANCELADO"));

            List<string> colecciones = await (await E.BaseDatos.ListCollectionNamesAsync()).ToListAsync();
            string? auditoria = colecciones.FirstOrDefault(n => n.StartsWith("auditoria", StringComparison.OrdinalIgnoreCase));
            Assert.True(auditoria != null, "No existe una colección de auditoría: RF-049 no está implementado en esta entrega.");

            List<BsonDocument> eventos = await E.BaseDatos.GetCollection<BsonDocument>(auditoria!).Find(new BsonDocument()).ToListAsync();
            Assert.Contains(eventos, e => e.Names.Any(n => n.Contains("usuario", StringComparison.OrdinalIgnoreCase) || n.Contains("actor", StringComparison.OrdinalIgnoreCase))
                                       && e.Names.Any(n => n.Contains("fecha", StringComparison.OrdinalIgnoreCase))
                                       && e.Names.Any(n => n.Contains("operacion", StringComparison.OrdinalIgnoreCase))
                                       && e.Names.Any(n => n.Contains("resultado", StringComparison.OrdinalIgnoreCase)));
        }
    }
}
