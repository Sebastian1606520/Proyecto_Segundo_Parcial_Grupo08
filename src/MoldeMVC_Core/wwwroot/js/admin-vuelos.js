$(function () {
    // Validación del rango de fechas (obligatorio, Hasta >= Desde, máximo 366 días)
    function rangoValido() {
        var desde = $('#desde').val();
        var hasta = $('#hasta').val();
        if (!desde || !hasta) return false;
        if (hasta < desde) return false;
        var dias = (new Date(hasta) - new Date(desde)) / 86400000;
        return dias <= 366;
    }

    $('#desde, #hasta').on('change', function () {
        if (rangoValido()) {
            $('#errorRango').addClass('d-none').removeClass('d-block');
        }
    });

    $('#formFiltros').on('submit', function (e) {
        if (!rangoValido()) {
            e.preventDefault();
            $('#errorRango').removeClass('d-none').addClass('d-block');
        }
    });

    // Generar vuelos: usa el rango que está escrito en los filtros
    $('#formGenerar').on('submit', function (e) {
        if (!rangoValido()) {
            e.preventDefault();
            $('#errorRango').removeClass('d-none').addClass('d-block');
            return;
        }
        $('#formGenerar input[name="desde"]').val($('#desde').val());
        $('#formGenerar input[name="hasta"]').val($('#hasta').val());
        $('button[form="formGenerar"]').attr('disabled', 'disabled').text('Generando vuelos…');
    });
});
