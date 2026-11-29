// Vuelve a la página anterior; si se abrió directamente, va al inicio
function volverAtras() {
    if (document.referrer && window.history.length > 1) {
        window.history.back();
    } else {
        window.location.href = '/';
    }
}

document.getElementById('btnRegresar').addEventListener('click', volverAtras);
