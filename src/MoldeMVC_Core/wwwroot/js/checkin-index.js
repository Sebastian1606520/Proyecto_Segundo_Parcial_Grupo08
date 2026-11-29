$(function () {
    // ---- Paso 1: validación del formulario de búsqueda ----
    $('#codigo').on('input', function () {
        $(this).val($(this).val().toUpperCase().replace(/\s/g, ''));
    });

    $('#formBuscar').on('submit', function (e) {
        var codigo = $.trim($('#codigo').val()).toUpperCase();
        var documento = $.trim($('#documento').val());
        var valido = true;

        if (!/^RV\d{8}$/.test(codigo)) {
            $('#errorCodigo').removeClass('d-none');
            $('#codigo').addClass('is-invalid');
            valido = false;
        } else {
            $('#errorCodigo').addClass('d-none');
            $('#codigo').removeClass('is-invalid');
        }

        if (documento.length < 5 || documento.length > 20) {
            $('#errorDocumento').removeClass('d-none');
            $('#documento').addClass('is-invalid');
            valido = false;
        } else {
            $('#errorDocumento').addClass('d-none');
            $('#documento').removeClass('is-invalid');
        }

        if (!valido) {
            e.preventDefault();
        } else {
            $('#btnBuscar').attr('disabled', 'disabled').text('Buscando reserva…');
        }
    });

    // ---- Paso 2: selección de pasajeros ----
    $('#seleccionarTodos').on('change', function () {
        $('.chk-asignacion').prop('checked', $(this).is(':checked'));
    });

    // En móvil, las casillas marcan las mismas asignaciones del formulario
    $('.chk-movil').on('change', function () {
        var id = $(this).data('asignacion');
        $('.chk-asignacion[value="' + id + '"]').prop('checked', $(this).is(':checked'));
    });

    $('#formCheckIn').on('submit', function (e) {
        if ($('.chk-asignacion:checked').length === 0) {
            e.preventDefault();
            $('#errorSeleccion').removeClass('d-none');
            return;
        }
        $('#btnConfirmar').attr('disabled', 'disabled').text('Registrando check-in…');
    });
});
