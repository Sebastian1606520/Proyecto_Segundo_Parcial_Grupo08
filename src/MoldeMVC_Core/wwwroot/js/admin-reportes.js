$(function () {
    // Muestra solo los estados que corresponden a la consulta elegida
    function filtrarEstados() {
        var consulta = $('#consulta').val();
        $('#estado option[data-consulta]').each(function () {
            var visible = $(this).data('consulta') === consulta;
            $(this).prop('hidden', !visible).prop('disabled', !visible);
        });
        var seleccion = $('#estado option:selected');
        if (seleccion.length && seleccion.prop('disabled')) {
            $('#estado').val('');
        }
    }

    filtrarEstados();
    $('#consulta').on('change', filtrarEstados);

    // Validación del rango de fechas (obligatorio, Hasta >= Desde, máximo 366 días)
    function rangoValido() {
        var desde = $('#desde').val();
        var hasta = $('#hasta').val();
        if (!desde || !hasta) return false;
        if (hasta < desde) return false;
        return (new Date(hasta) - new Date(desde)) / 86400000 <= 366;
    }

    $('#formReporte').on('submit', function (e) {
        if (!rangoValido()) {
            e.preventDefault();
            $('#errorRango').removeClass('d-none').addClass('d-block');
            return;
        }
        $('#btnConsultar').attr('disabled', 'disabled').text('Consultando…');
    });
});
