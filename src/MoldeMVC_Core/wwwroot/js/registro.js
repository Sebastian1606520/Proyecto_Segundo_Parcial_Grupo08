$(function () {
    var $chk = $('#Input_AceptoCondiciones');
    var $msg = $('[data-valmsg-for="Input.AceptoCondiciones"]');

    $('#registerForm').on('submit', function (e) {
        if (!$chk.is(':checked')) {
            e.preventDefault();
            $msg.text('Debe aceptar el aviso de privacidad y las condiciones.');
            $chk.trigger('focus');
        }
    });

    $chk.on('change', function () {
        if ($chk.is(':checked')) { $msg.text(''); }
    });
});
