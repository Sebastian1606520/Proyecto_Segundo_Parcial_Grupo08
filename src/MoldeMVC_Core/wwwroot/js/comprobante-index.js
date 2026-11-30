$(function () {
    // Validación del rango de fechas
    function rangoValido() {
        var desde = $('#desde').val();
        var hasta = $('#hasta').val();
        return !(desde && hasta && hasta < desde);
    }

    $('#desde, #hasta').on('change', function () {
        if (rangoValido()) {
            $('#errorRango').addClass('d-none').removeClass('d-block');
            $('#hasta').removeClass('is-invalid');
        }
    });

    $('#formFiltros').on('submit', function (e) {
        if (!rangoValido()) {
            e.preventDefault();
            $('#errorRango').removeClass('d-none').addClass('d-block');
            $('#hasta').addClass('is-invalid').focus();
        }
    });

    // Imprimir o guardar como PDF desde el navegador
    $('#btnImprimir').on('click', function () {
        window.print();
    });
});
