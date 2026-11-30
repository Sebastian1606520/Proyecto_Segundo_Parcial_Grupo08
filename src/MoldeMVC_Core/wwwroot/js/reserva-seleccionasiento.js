// Cada tramo se valida por separado: en el itinerario de Galápagos cada pasajero
// necesita un asiento en el tramo 1 y otro en el tramo 2 (DP-09)
var maxPasajeros = parseInt(document.getElementById('maxPasajeros').value, 10);
var totalTramos = parseInt(document.getElementById('totalTramos').value, 10);

function marcadosDelTramo(k) {
    return document.querySelectorAll('.seat-checkbox[data-tramo="' + k + '"]:checked');
}

function actualizarEstadoAsientos(ultimoMarcado) {
    // 1. No más asientos que pasajeros en cada tramo
    for (var k = 0; k < totalTramos; k++) {
        if (marcadosDelTramo(k).length > maxPasajeros) {
            if (ultimoMarcado) {
                ultimoMarcado.checked = false;
            }
            alert('Solo puede seleccionar ' + maxPasajeros + ' asiento(s)' + (totalTramos > 1 ? ' en cada tramo.' : ' para este vuelo.'));
            break;
        }
    }

    // 2. Tarjeta de cada pasajero: su asiento en cada tramo
    for (var p = 1; p <= maxPasajeros; p++) {
        var slot = document.getElementById('slot-pasajero-' + p);
        var badge = document.getElementById('badge-pasajero-' + p);
        var subtitulo = document.getElementById('subtitulo-pasajero-' + p);
        var btnQuitar = document.getElementById('btn-quitar-' + p);
        if (!slot || !badge || !subtitulo || !btnQuitar) continue;

        var codigos = [];
        var ids = [];
        for (var t = 0; t < totalTramos; t++) {
            var marcados = marcadosDelTramo(t);
            if (p <= marcados.length) {
                codigos.push(marcados[p - 1].getAttribute('data-codigo') || '');
                ids.push(marcados[p - 1].id);
            }
        }

        if (codigos.length > 0) {
            badge.textContent = codigos.join(' / ');
            badge.className = 'badge bg-dark text-warning border px-3 py-2 fs-6 fw-bold shadow-sm';
            btnQuitar.setAttribute('data-target-ids', ids.join(','));
            btnQuitar.classList.remove('d-none');
        } else {
            badge.innerHTML = '&mdash;';
            badge.className = 'badge bg-light text-muted border px-3 py-2 fs-6 fw-bold';
            btnQuitar.removeAttribute('data-target-ids');
            btnQuitar.classList.add('d-none');
        }

        if (codigos.length === totalTramos) {
            subtitulo.textContent = totalTramos > 1 ? 'Asientos asignados en ambos tramos' : 'Asiento asignado';
            subtitulo.className = 'text-success small fw-semibold';
            slot.classList.add('assigned');
        } else {
            subtitulo.textContent = codigos.length === 0 ? 'Pendiente de selección' : 'Falta el asiento del tramo ' + (codigos.length + 1);
            subtitulo.className = 'text-muted small';
            slot.classList.remove('assigned');
        }
    }

    // 3. Continuar solo con todos los asientos de todos los tramos
    var completo = true;
    for (var j = 0; j < totalTramos; j++) {
        if (marcadosDelTramo(j).length !== maxPasajeros) completo = false;
    }
    var btn = document.getElementById('btnContinuar');
    if (btn) {
        if (completo) {
            btn.removeAttribute('disabled');
        } else {
            btn.setAttribute('disabled', 'disabled');
        }
    }
}

// Al marcar o desmarcar una butaca del avión
document.addEventListener('change', function (ev) {
    var target = ev.target;
    if (target && target.classList && target.classList.contains('seat-checkbox')) {
        actualizarEstadoAsientos(target.checked ? target : null);
    }
});

// Botón «×» de un pasajero: libera sus asientos en todos los tramos
document.addEventListener('click', function (ev) {
    var btn = ev.target;
    if (btn && btn.classList && btn.classList.contains('btn-remove-seat')) {
        ev.preventDefault();
        var ids = (btn.getAttribute('data-target-ids') || '').split(',');
        for (var i = 0; i < ids.length; i++) {
            var input = ids[i] ? document.getElementById(ids[i]) : null;
            if (input) {
                input.checked = false;   // también funciona con radios (1 pasajero)
            }
        }
        actualizarEstadoAsientos(null);
    }
});
