document.addEventListener('DOMContentLoaded', function () {
    var check = document.getElementById('checkCondiciones');
    var botones = document.querySelectorAll('.btn-accion');
    var inputAccion = document.getElementById('accionBoton');
    var form = document.getElementById('formConfirmarReserva');

    if (check) {
        check.addEventListener('change', function () {
            for (var i = 0; i < botones.length; i++) {
                botones[i].disabled = !check.checked;
            }
        });
    }

    for (var j = 0; j < botones.length; j++) {
        botones[j].addEventListener('click', function (e) {
            var accion = e.currentTarget.getAttribute('data-accion');
            if (inputAccion && accion) {
                inputAccion.value = accion;
            }
        });
    }

    if (form) {
        form.addEventListener('submit', function () {
            for (var k = 0; k < botones.length; k++) {
                botones[k].disabled = true;
            }
        });
    }
});
