// Comprobante de check-in: botón de impresión
document.addEventListener('DOMContentLoaded', function () {
    var boton = document.getElementById('btnImprimirPase');
    if (boton) {
        boton.addEventListener('click', function () {
            window.print();
        });
    }
});
