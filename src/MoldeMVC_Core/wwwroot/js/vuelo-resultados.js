document.addEventListener('DOMContentLoaded', function () {
    var botonesFiltro = document.querySelectorAll('.btn-filtro');
    var tarjetas = document.querySelectorAll('.tarjeta-vuelo');
    var labelConteo = document.getElementById('conteoVuelos');

    for (var i = 0; i < botonesFiltro.length; i++) {
        botonesFiltro[i].addEventListener('click', function (e) {
            var btnActivo = e.currentTarget;
            if (!btnActivo) return;

            for (var b = 0; b < botonesFiltro.length; b++) {
                botonesFiltro[b].classList.remove('active');
            }
            btnActivo.classList.add('active');

            var filtro = btnActivo.getAttribute('data-filtro');
            var contador = 0;

            for (var t = 0; t < tarjetas.length; t++) {
                var tarjeta = tarjetas[t];
                var jornada = tarjeta.getAttribute('data-jornada');

                if (filtro === 'todos' || jornada === filtro) {
                    tarjeta.style.display = '';
                    contador++;
                } else {
                    tarjeta.style.display = 'none';
                }
            }

            if (labelConteo) {
                labelConteo.textContent = contador.toString();
            }
        });
    }
});
