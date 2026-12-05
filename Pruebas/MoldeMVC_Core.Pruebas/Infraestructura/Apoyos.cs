using System.Diagnostics.CodeAnalysis;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.Extensions.FileProviders;

namespace MoldeMVC_Core.Pruebas.Infraestructura
{
    // Sesión en memoria: la selección temporal de las pantallas 8 a 10 se guarda en Session
    public class SesionMemoria : ISession
    {
        private readonly Dictionary<string, byte[]> _datos = new();

        public bool IsAvailable => true;
        public string Id { get; } = Guid.NewGuid().ToString();
        public IEnumerable<string> Keys => _datos.Keys;

        public void Clear() => _datos.Clear();
        public Task CommitAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task LoadAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void Remove(string key) => _datos.Remove(key);
        public void Set(string key, byte[] value) => _datos[key] = value;
        public bool TryGetValue(string key, [NotNullWhen(true)] out byte[]? value) => _datos.TryGetValue(key, out value);
    }

    // TempData sin cookie: los mensajes quedan en el diccionario del controlador para revisarlos
    public class TempDataVacio : ITempDataProvider
    {
        public IDictionary<string, object> LoadTempData(HttpContext context) => new Dictionary<string, object>();
        public void SaveTempData(HttpContext context, IDictionary<string, object> values) { }
    }

    // Url para las páginas de Identity (Register usa Url.Content y Url.Page)
    public class UrlFalso : IUrlHelper
    {
        public UrlFalso(ActionContext actionContext) { ActionContext = actionContext; }
        public ActionContext ActionContext { get; }
        public string? Action(UrlActionContext actionContext) => "/";
        [return: NotNullIfNotNull("contentPath")]
        public string? Content(string? contentPath) => contentPath == null ? null : contentPath.Replace("~", "");
        public bool IsLocalUrl([NotNullWhen(true)] string? url) => url != null && url.StartsWith("/");
        public string? Link(string? routeName, object? values) => "/";
        public string? RouteUrl(UrlRouteContext routeContext) => "/";
    }

    // Correo de confirmación que no envía nada
    public class CorreoFalso : IEmailSender
    {
        public Task SendEmailAsync(string email, string subject, string htmlMessage) => Task.CompletedTask;
    }

    // Entorno web mínimo que pide la interfaz por defecto de Identity
    public class EntornoWebFalso : IWebHostEnvironment
    {
        public string WebRootPath { get; set; } = "";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ApplicationName { get; set; } = "MoldeMVC_Core";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = "";
        public string EnvironmentName { get; set; } = "Development";
    }
}
