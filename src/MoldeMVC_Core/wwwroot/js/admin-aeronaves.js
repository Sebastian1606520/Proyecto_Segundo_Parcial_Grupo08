$(function () {
    $('#matricula').on('input', function () {
        $(this).val($(this).val().toUpperCase());
    });

    $('#formAeronave').on('submit', function (e) {
        var matricula = $.trim($('#matricula').val());
        if (matricula.length === 0 || matricula.length > 15) {
            e.preventDefault();
            $('#errorMatricula').removeClass('d-none');
            $('#matricula').addClass('is-invalid').focus();
            return;
        }
        $('#btnGuardar').attr('disabled', 'disabled').text('Guardando…');
    });
});
