// =====================================================================
// Aerolinea VIP - scripts propios (site.js queda como viene en el molde)
// Wireframes, nota 7: jQuery solo para mejorar la experiencia;
// toda regla se vuelve a validar en el servidor.
// =====================================================================
$(function () {
        // ---------- Regla "debemarcar": una casilla que debe estar marcada (aviso de privacidad) ----------
    // jquery.validate.unobtrusive omite las casillas en "required"; esta regla si las valida.
    // Se registra aqui, antes de que unobtrusive lea los formularios.
    if ($.validator && $.validator.unobtrusive) {
        $.validator.unobtrusive.adapters.addBool("debemarcar", "required");
    }

    // ---------- A1: "*" en las etiquetas de los campos obligatorios ----------
    // Los campos [Required] de los Metadata Types llegan con data-val-required
    $("[data-val-required]").each(function () {
        var id = this.id;
        if (!id) return;
        var etiqueta = $("label[for='" + id + "']");
        if (etiqueta.length && etiqueta.find(".obligatorio").length === 0) {
            etiqueta.append('<span class="obligatorio"> *</span>');
        }
    });

    // ---------- Filas dinamicas (frecuencias de la ruta, tramos del itinerario) ----------
    // Boton: <button data-agregar-fila data-tabla="#tabla" data-plantilla="#plantilla" data-numerar=".orden">
    $("[data-agregar-fila]").on("click", function () {
        var boton = $(this);
        var cuerpo = $(boton.data("tabla")).find("tbody");
        // Clave unica para el binding de listas de ASP.NET (name="lista[clave].campo")
        var clave = Date.now().toString(36) + Math.random().toString(36).slice(2, 6);
        var html = $(boton.data("plantilla")).html().split("__k__").join(clave);
        cuerpo.append(html);

        // Numera automaticamente el orden (tramos)
        var numerar = boton.data("numerar");
        if (numerar) {
            var campos = cuerpo.find(numerar);
            campos.last().val(campos.length);
        }
        cuerpo.find("tr").last().find("input, select").first().trigger("focus");
    });

    $(document).on("click", ".quitar-fila", function () {
        $(this).closest("tr").remove();
    });

    // ---------- Recargar la pagina al elegir reserva o vuelo (asignar asiento) ----------
    // <select data-recargar="reservaId,vueloId">: se recarga con esos valores para ver los asientos libres
    $("select[data-recargar]").on("change", function () {
        var parametros = {};
        $.each($(this).data("recargar").split(","), function (_, campo) {
            parametros[campo] = $("#" + campo).val() || "";
        });
        window.location.search = "?" + $.param(parametros);
    });

    // ---------- Filtros: enviar el formulario al cambiar la lista (catalogos, reservas) ----------
    $("select[data-enviar-al-cambiar]").on("change", function () {
        this.form.submit();
    });

    // ---------- Imprimir o guardar en PDF el comprobante (pantalla 16) ----------
    $("[data-imprimir]").on("click", function () {
        window.print();
    });

        // ---------- Estado de carga: «Creando cuenta…» con el boton deshabilitado (pantalla 3) ----------
    $("form").on("submit", function () {
        var form = $(this);
        // Solo si la validacion de jQuery dejo pasar el formulario
        if (form.valid && !form.valid()) return;
        form.find("button[data-texto-cargando]").each(function () {
            $(this).prop("disabled", true).text($(this).data("texto-cargando"));
        });
    });



    // ---------- Confirmacion antes de enviar (eliminar un rol, etc.) ----------
    // <form data-confirmar="¿Seguro de eliminar este rol?">
    $("form[data-confirmar]").on("submit", function (e) {
        if (!window.confirm($(this).data("confirmar"))) {
            e.preventDefault();
        }
    });
});
