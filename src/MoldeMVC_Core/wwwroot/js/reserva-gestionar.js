$(function () {
    var requiereMotivo = document.getElementById('requiereMotivo').value === 'true';

    function motivoValido() {
        var largo = $.trim($('#motivo').val()).length;
        if (!requiereMotivo && largo === 0) return true;   // opcional en reservas pendientes
        return largo >= 10 && largo <= 300;
    }

    // Contador de caracteres
    $('#motivo').on('input', function () {
        $('#contadorMotivo').text($(this).val().length + ' / 300');
        if (motivoValido()) {
            $('#errorMotivo').addClass('d-none');
            $('#motivo').removeClass('is-invalid');
        }
    });

    // Abrir el modal solo si el motivo es válido
    $('#btnSolicitar').on('click', function () {
        if (!motivoValido()) {
            $('#errorMotivo').removeClass('d-none');
            $('#motivo').addClass('is-invalid').focus();
            return;
        }
        var modal = new bootstrap.Modal(document.getElementById('modalCancelar'));
        modal.show();
    });

    // Confirmar: evita doble envío y muestra estado de carga
    $('#btnConfirmar').on('click', function () {
        $(this).attr('disabled', 'disabled').text('Procesando solicitud…');
        $('#btnCerrarModal').attr('disabled', 'disabled');
        $('#formCancelar').submit();
    });
});
