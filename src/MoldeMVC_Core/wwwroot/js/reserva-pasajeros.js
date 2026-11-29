function validarCedulaEcuatoriana(cedula) {
    if (!cedula || cedula.length !== 10 || !/^\d+$/.test(cedula)) return false;
    var provincia = parseInt(cedula.substring(0, 2), 10);
    if ((provincia < 1 || provincia > 24) && provincia !== 30) return false;
    var tercerDigito = parseInt(cedula.substring(2, 3), 10);
    if (tercerDigito >= 6) return false;

    var suma = 0;
    var coeficientes = [2, 1, 2, 1, 2, 1, 2, 1, 2];
    for (var i = 0; i < 9; i++) {
        var valor = parseInt(cedula.charAt(i), 10) * coeficientes[i];
        suma += (valor >= 10) ? valor - 9 : valor;
    }
    var digitoVerificador = parseInt(cedula.charAt(9), 10);
    var decenaSuperior = Math.ceil(suma / 10) * 10;
    var resultado = decenaSuperior - suma;
    if (resultado === 10) resultado = 0;
    return resultado === digitoVerificador;
}

function validarCampoDocumento(indice) {
    var input = document.getElementById('doc_' + indice);
    var tipoSelect = document.getElementById('tipo_' + indice);
    var errorTag = document.getElementById('error_doc_' + indice);

    if (!input || !tipoSelect || !errorTag) return true;

    var tipo = tipoSelect.value;
    var valor = input.value.trim();
    var mensaje = '';

    if (tipo === 'CEDULA') {
        valor = valor.replace(/\D/g, '');
        input.value = valor;
        if (valor.length > 0 && (valor.length !== 10 || !validarCedulaEcuatoriana(valor))) {
            mensaje = '⚠ Cédula ecuatoriana no válida (debe tener 10 dígitos correctos).';
        }
    } else {
        valor = valor.toUpperCase();
        input.value = valor;
        if (valor.length > 0 && !/^[A-Z0-9]{5,20}$/.test(valor)) {
            mensaje = '⚠ El pasaporte debe tener entre 5 y 20 caracteres alfanuméricos.';
        }
    }

    if (mensaje) {
        errorTag.textContent = mensaje;
        errorTag.classList.remove('d-none');
        return false;
    } else {
        errorTag.classList.add('d-none');
        return true;
    }
}

document.addEventListener('input', function (ev) {
    var elem = ev.target;
    if (elem && elem.classList && elem.classList.contains('doc-input')) {
        validarCampoDocumento(elem.id.replace('doc_', ''));
    }
});

document.addEventListener('change', function (ev) {
    var elem = ev.target;
    if (elem && elem.classList && elem.classList.contains('tipo-doc-select')) {
        validarCampoDocumento(elem.getAttribute('data-index'));
    }
});

document.addEventListener('DOMContentLoaded', function () {
    var form = document.getElementById('formRegistroPasajeros');
    if (form) {
        form.addEventListener('submit', function (ev) {
            var inputs = document.querySelectorAll('.doc-input');
            var esValido = true;
            var documentos = [];

            for (var i = 0; i < inputs.length; i++) {
                var idx = inputs[i].id.replace('doc_', '');
                if (!validarCampoDocumento(idx)) {
                    esValido = false;
                }

                var tipoDoc = document.getElementById('tipo_' + idx);
                var clave = (tipoDoc ? tipoDoc.value : '') + '|' + inputs[i].value.trim().toUpperCase();

                if (inputs[i].value.trim() && documentos.indexOf(clave) !== -1) {
                    alert('No puede registrar el mismo número de documento para dos pasajeros.');
                    esValido = false;
                }
                documentos.push(clave);
            }

            if (!esValido) {
                ev.preventDefault();
            } else {
                var btn = document.getElementById('btnContinuar');
                if (btn) {
                    btn.setAttribute('disabled', 'disabled');
                    btn.textContent = 'Guardando…';
                }
            }
        });
    }
});
