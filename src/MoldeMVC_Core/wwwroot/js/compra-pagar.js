document.addEventListener('DOMContentLoaded', function () {
    var digitosEsperados = 16;
    var cvvEsperado = 3;
    var nombreMarca = 'VISA';

    var marcasRadios = document.querySelectorAll('.brand-radio-input');
    var inputNumero = document.getElementById('inputNumeroVisual');
    var inputTitular = document.getElementById('inputTitularVisual');
    var inputVence = document.getElementById('inputVenceVisual');
    var inputCvv = document.getElementById('inputCvvVisual');
    var ayudaNumero = document.getElementById('ayudaNumero');
    var ayudaCvv = document.getElementById('ayudaCvv');
    var btnAbrirModal = document.getElementById('btnAbrirModal');
    var formReal = document.getElementById('formRealPago');
    var btnEjecutarPago = document.getElementById('btnEjecutarPago');
    var btnCancelarModal = document.getElementById('btnCancelarModal');

    for (var i = 0; i < marcasRadios.length; i++) {
        marcasRadios[i].addEventListener('change', function (e) {
            var target = e.target;
            if (target && target.checked) {
                nombreMarca = target.value;
                digitosEsperados = parseInt(target.getAttribute('data-len') || '16', 10);
                cvvEsperado = parseInt(target.getAttribute('data-cvv') || '3', 10);

                if (inputCvv) {
                    inputCvv.setAttribute('maxlength', cvvEsperado.toString());
                }
                if (ayudaCvv) {
                    ayudaCvv.textContent = cvvEsperado + ' dígitos al reverso';
                }
                if (ayudaNumero) {
                    ayudaNumero.textContent = 'Ingrese los ' + digitosEsperados + ' dígitos para ' + nombreMarca + '.';
                }
                if (inputNumero) {
                    inputNumero.value = '';
                }
            }
        });
    }

    if (inputNumero) {
        inputNumero.addEventListener('input', function () {
            var valor = inputNumero.value.replace(/\D/g, '');
            if (valor.length > digitosEsperados) {
                valor = valor.substring(0, digitosEsperados);
            }
            var partes = [];
            for (var j = 0; j < valor.length; j += 4) {
                partes.push(valor.substring(j, j + 4));
            }
            inputNumero.value = partes.join(' ');
        });
    }

    if (inputVence) {
        inputVence.addEventListener('input', function () {
            var v = inputVence.value.replace(/\D/g, '');
            if (v.length > 4) v = v.substring(0, 4);

            if (v.length >= 2) {
                var mes = parseInt(v.substring(0, 2), 10);
                if (mes > 12) v = '12' + v.substring(2);
                if (mes === 0) v = '01' + v.substring(2);
                inputVence.value = v.substring(0, 2) + '/' + v.substring(2);
            } else {
                inputVence.value = v;
            }
        });
    }

    if (inputCvv) {
        inputCvv.addEventListener('input', function () {
            inputCvv.value = inputCvv.value.replace(/\D/g, '');
        });
    }

    if (btnAbrirModal) {
        btnAbrirModal.addEventListener('click', function () {
            var num = inputNumero ? inputNumero.value.replace(/\D/g, '') : '';
            var titular = inputTitular ? inputTitular.value.trim() : '';
            var vence = inputVence ? inputVence.value.trim() : '';
            var cvv = inputCvv ? inputCvv.value.trim() : '';

            if (num.length !== digitosEsperados) {
                alert('El número de tarjeta debe tener exactamente ' + digitosEsperados + ' dígitos para ' + nombreMarca + '.');
                if (inputNumero) inputNumero.focus();
                return;
            }

            if (titular.length < 3) {
                alert('Por favor ingrese el nombre del titular como figura en el plástico.');
                if (inputTitular) inputTitular.focus();
                return;
            }

            if (vence.length !== 5) {
                alert('Ingrese una fecha de vencimiento válida en formato MM/AA.');
                if (inputVence) inputVence.focus();
                return;
            }

            var mesExp = parseInt(vence.substring(0, 2), 10);
            var anioExp = 2000 + parseInt(vence.substring(3, 5), 10);
            var hoy = new Date();
            if (anioExp < hoy.getFullYear() || (anioExp === hoy.getFullYear() && mesExp < hoy.getMonth() + 1)) {
                alert('La tarjeta se encuentra vencida.');
                if (inputVence) inputVence.focus();
                return;
            }

            if (cvv.length !== cvvEsperado) {
                alert('El código de seguridad debe tener exactamente ' + cvvEsperado + ' dígitos.');
                if (inputCvv) inputCvv.focus();
                return;
            }

            var modalElem = document.getElementById('modalConfirmarPago');
            if (modalElem && window['bootstrap']) {
                var modalInstancia = new window['bootstrap'].Modal(modalElem);
                modalInstancia.show();
            } else if (confirm('¿Confirma el pago simulado de esta reserva?')) {
                // Respaldo si el script de Bootstrap no cargó: se envía sin el modal
                formReal.submit();
            }
        });
    }

    if (formReal) {
        formReal.addEventListener('submit', function () {
            if (btnEjecutarPago) {
                btnEjecutarPago.setAttribute('disabled', 'disabled');
                btnEjecutarPago.textContent = 'Procesando pago simulado...';
            }
            if (btnCancelarModal) {
                btnCancelarModal.setAttribute('disabled', 'disabled');
            }
        });
    }
});
