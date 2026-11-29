$(function () {
    // Modal de eliminación: carga los datos del pasajero elegido
    $('.btn-eliminar').on('click', function () {
        $('#idEliminar').val($(this).data('id'));
        $('#nombreEliminar').text($(this).data('nombre'));
        if (parseInt($(this).data('asignaciones'), 10) > 0) {
            $('#avisoEliminar').removeClass('d-none');
        } else {
            $('#avisoEliminar').addClass('d-none');
        }
        var modal = new bootstrap.Modal(document.getElementById('modalEliminar'));
        modal.show();
    });

    // Validación del formulario de pasajero
    $('#formGuardarPasajero').on('submit', function (e) {
        var tipo = $('#tipoDocumentoCodigo').val();
        var numero = $.trim($('#numeroDocumento').val());
        var nombres = $.trim($('#nombres').val());
        var apellidos = $.trim($('#apellidos').val());
        var correo = $.trim($('#correo').val());
        var mensaje = '';

        if (tipo === 'CEDULA' && !/^\d{10}$/.test(numero)) {
            mensaje = 'La cédula debe contener exactamente 10 dígitos numéricos.';
        } else if (numero.length < 5 || numero.length > 20) {
            mensaje = 'El número de documento debe tener entre 5 y 20 caracteres.';
        } else if (nombres.length === 0 || apellidos.length === 0) {
            mensaje = 'Nombres y apellidos son obligatorios.';
        } else if (correo.length > 0 && !/^[^\x40\s]+\x40[^\x40\s]+\.[^\x40\s]+$/.test(correo)) {
            mensaje = 'El correo electrónico no tiene un formato válido.';
        }

        if (mensaje !== '') {
            e.preventDefault();
            $('#errorPasajero').text('⚠ ' + mensaje).removeClass('d-none');
        }
    });
});
