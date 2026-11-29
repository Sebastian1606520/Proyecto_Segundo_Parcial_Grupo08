document.addEventListener('DOMContentLoaded', function () {
    var form = document.getElementById('formBuscarVuelos');
    if (form) {
        form.addEventListener('submit', function (e) {
            var selectOrigen = document.getElementById('selectOrigen');
            var selectDestino = document.getElementById('selectDestino');

            var origen = selectOrigen ? selectOrigen.value : '';
            var destino = selectDestino ? selectDestino.value : '';

            if (origen && destino && origen === destino) {
                e.preventDefault();
                alert('El aeropuerto de origen y el de destino deben ser diferentes.');
            }
        });
    }
});
