// =====================================================================
// Aerolinea VIP - scripts propios (site.js queda como viene en el molde)
// jQuery solo para mejorar la experiencia;
// toda regla se vuelve a validar en el servidor.
// =====================================================================
$(function () {

    // ---------- Regla "debemarcar": una casilla que debe estar marcada (aviso de privacidad) ----------
    // jquery.validate.unobtrusive omite las casillas en "required"; esta regla si las valida.
    // Se registra aqui, antes de que unobtrusive lea los formularios.
    if ($.validator && $.validator.unobtrusive) {
        $.validator.unobtrusive.adapters.addBool("debemarcar", "required");

        // Mensajes por defecto de jQuery Validate en espanol (por ejemplo, de los atributos min y max)
        $.extend($.validator.messages, {
            required: "Este campo es obligatorio.",
            number: "Ingrese un número válido.",
            digits: "Ingrese solo dígitos.",
            email: "Ingrese un correo válido.",
            date: "Ingrese una fecha válida.",
            min: $.validator.format("Ingrese un valor mayor o igual a {0}."),
            max: $.validator.format("Ingrese un valor menor o igual a {0}."),
            range: $.validator.format("Ingrese un valor entre {0} y {1}."),
            minlength: $.validator.format("Ingrese al menos {0} caracteres."),
            maxlength: $.validator.format("Ingrese máximo {0} caracteres.")
        });

        // ---------- Busqueda de vuelos: fecha no anterior a hoy y destino distinto del origen ----------
        $.validator.addMethod("noanterior", function (valor) {
            if (!valor) return true;
            var hoy = new Date();
            var texto = hoy.getFullYear() + "-" + ("0" + (hoy.getMonth() + 1)).slice(-2) + "-" + ("0" + hoy.getDate()).slice(-2);
            return valor >= texto;
        });
        $.validator.unobtrusive.adapters.addBool("noanterior");

        $.validator.addMethod("distintode", function (valor, elemento, otro) {
            return !valor || valor !== $(otro).val();
        });
        $.validator.unobtrusive.adapters.addSingleVal("distintode", "otro");

        // ---------- Pago: cantidad exacta de digitos segun la marca elegida ----------
        // data-val-largomarca-dato="longitud" (numero) o "codigo" (codigo de seguridad)
        $.validator.addMethod("largomarca", function (valor, elemento, dato) {
            var largo = parseInt($("input[name=marcaTarjeta]:checked").data(dato), 10);
            return this.optional(elemento) || !largo || valor.replace(/[^0-9]/g, "").length === largo;
        }, function (dato) {
            var marca = $("input[name=marcaTarjeta]:checked");
            return (dato === "codigo" ? "El código de seguridad de " : "Una tarjeta ") + marca.data("texto") +
                " tiene " + marca.data(dato) + " dígitos.";
        });
        $.validator.unobtrusive.adapters.add("largomarca", ["dato"], function (o) {
            o.rules.largomarca = o.params.dato;
        });

        // ---------- Mis reservas: «Hasta» no puede ser anterior a «Desde» ----------
        $.validator.addMethod("noantesde", function (valor, elemento, otro) {
            var desde = $(otro).val();
            return !valor || !desde || valor >= desde;
        });
        $.validator.unobtrusive.adapters.addSingleVal("noantesde", "otro");

        // ---------- Reportes: el rango de fechas no supera N dias ----------
        $.validator.addMethod("maximodias", function (valor, elemento, p) {
            var desde = $(p.otro).val();
            if (!valor || !desde) return true;
            return (new Date(valor) - new Date(desde)) / 86400000 <= parseInt(p.dias, 10);
        });
        $.validator.unobtrusive.adapters.add("maximodias", ["otro", "dias"], function (o) {
            o.rules.maximodias = { otro: o.params.otro, dias: o.params.dias };
            o.messages.maximodias = o.message;
        });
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

    // ---------- Imprimir o guardar en PDF el comprobante ----------
    $("[data-imprimir]").on("click", function () {
        window.print();
    });

    // ---------- Filtros segun la consulta elegida ----------
    // Ruta y aeronave solo aplican a la ocupacion; el estado muestra los del catalogo de esa consulta
    function filtrosDeConsulta() {
        var consulta = $("#consulta").val();
        $("[data-solo-consulta]").each(function () {
            var aplica = $(this).data("solo-consulta") === consulta;
            $(this).prop("disabled", !aplica);
            if (!aplica) $(this).val("");
        });
        var estado = $("select[data-estados-por-consulta]");
        estado.find("option[data-consulta]").each(function () {
            var visible = $(this).data("consulta") === consulta;
            $(this).prop("hidden", !visible).prop("disabled", !visible);
            if (!visible && this.selected) estado.val("");
        });
    }
    if ($("#formReportes").length) {
        $("#consulta").on("change", filtrosDeConsulta);
        filtrosDeConsulta();
    }

    // ---------- Estado de carga mientras se descarga el PDF ----------
    $("a[data-generando-pdf]").on("click", function () {
        var enlace = $(this), texto = enlace.text();
        enlace.addClass("disabled").attr("aria-disabled", "true").text("Generando PDF…");
        setTimeout(function () {
            enlace.removeClass("disabled").removeAttr("aria-disabled").text(texto);
        }, 3000);
    });

    // ---------- Validar de nuevo un campo con error apenas cambia su valor ----------
    // (por ejemplo, una fecha elegida en el calendario): el mensaje se quita antes de pulsar
    // el boton y la pagina no se mueve en medio del clic.
    $(document).on("input change", "form [data-val=true]", function () {
        if ($(this).hasClass("input-validation-error") && $(this.form).data("validator")) {
            $(this).valid();
        }
    });

    // ---------- Estado de carga: «Creando cuenta…» con el boton deshabilitado ----------
    $("form").on("submit", function (e) {
        var form = $(this);
        // Solo si la validacion de jQuery dejo pasar el formulario
        if (form.valid && !form.valid()) return;
        // Un boton deshabilitado no envia su valor: se copia el del boton pulsado (ej.: accion=pagar)
        var pulsado = e.originalEvent && e.originalEvent.submitter;
        if (pulsado && pulsado.name) {
            $("<input>", { type: "hidden", name: pulsado.name, value: pulsado.value }).appendTo(form);
        }
        form.find("button[data-texto-cargando]").each(function () {
            $(this).prop("disabled", true).text($(this).data("texto-cargando"));
        });
    });

    // ---------- Busqueda: el destino se filtra por las rutas activas del origen ----------
    // Los destinos de cada origen vienen en una lista oculta de la misma pagina
    $("select[data-destinos]").on("change", function () {
        var origen = $(this);
        var form = origen.closest("form");
        var destino = form.find("#destino");
        var boton = form.find("button[type=submit]");
        var lista = $(origen.data("destinos")).find("option").filter(function () {
            return $(this).attr("data-origen") === origen.val();
        });
        destino.empty();
        if (lista.length === 0) {
            destino.append($("<option>", { value: "", text: "Sin destinos disponibles" }));
            boton.prop("disabled", true);
            return;
        }
        destino.append($("<option>", { value: "", text: "Seleccionar destino" }));
        lista.each(function () {
            destino.append($("<option>", { value: $(this).val(), text: $(this).text() }));
        });
        boton.prop("disabled", false);
    });

    // ---------- Busqueda: «Limpiar filtros» restablece los valores iniciales sin recargar ----------
    $("[data-limpiar-busqueda]").on("click", function () {
        var form = $(this).closest("form");
        form.find("#origen").val("UIO").trigger("change");
        form.find("#fecha").val("");
        form.find("#pasajeros").val("1");
        if (form.validate) form.validate().resetForm();
        form.find(".input-validation-error").removeClass("input-validation-error");
    });

    // ---------- Seleccion de asientos en el plano del avion ----------
    // Clic en un asiento verde: lo asigna al pasajero activo en ese tramo (borde negro + ✓).
    // Un asiento por pasajero y por tramo, sin repetir; «Continuar» se habilita cuando todos tienen asiento.
    var selector = $(".selector-asientos");
    if (selector.length) {
        var pasajeros = parseInt(selector.data("pasajeros"), 10);
        var tramos = parseInt(selector.data("tramos"), 10);
        var elegidos = {}; // "p-t" -> { numero, codigo }
        var formAsientos = $("#formAsientos");

        var activo = function () { return parseInt($("input[name=pasajeroActivo]:checked").val(), 10); };
        var tramoActual = function () { return tramos > 1 ? parseInt($(".nav-link.active[data-tramo-tab]").data("tramo-tab"), 10) : 1; };
        var anunciar = function (texto) { $("#anuncioAsiento").text(texto); };

        var pintar = function () {
            selector.find(".cabina-asiento").removeClass("asiento-seleccionado").attr("aria-pressed", "false").find(".marca-seleccion").remove();
            formAsientos.find("#asientosElegidos").empty();
            var faltan = [];
            for (var p = 1; p <= pasajeros; p++) {
                for (var t = 1; t <= tramos; t++) {
                    var e = elegidos[p + "-" + t];
                    $("#sel-" + p + "-" + t).text(e ? e.codigo : "—");
                    if (e) {
                        selector.find(".cabina-asiento[data-tramo=" + t + "][data-numero=" + e.numero + "]")
                            .addClass("asiento-seleccionado").attr("aria-pressed", "true")
                            .append('<span class="marca-seleccion" aria-hidden="true">✓ P' + p + '</span>');
                        $("<input>", { type: "hidden", name: "asientos", value: p + "|" + t + "|" + e.numero }).appendTo(formAsientos.find("#asientosElegidos"));
                    } else {
                        faltan.push("Pasajero " + p + (tramos > 1 ? " en el tramo " + t : ""));
                    }
                }
            }
            formAsientos.find("button[type=submit]").prop("disabled", faltan.length > 0);
            $("#faltaAsiento").text(faltan.length ? "Falta asignar asiento: " + faltan.join(", ") + "." : "");
        };

        // Seleccion previa (volver del paso 2 o asiento rechazado por el servidor)
        // Texto "pasajero-tramo-asiento,..." que escribe la vista
        $.each((selector.attr("data-seleccion") || "").split(","), function (_, texto) {
            var s = texto.split("-");
            if (s.length !== 3) return;
            var boton = selector.find(".cabina-asiento[data-tramo=" + s[1] + "][data-numero=" + s[2] + "]");
            if (boton.length) elegidos[s[0] + "-" + s[1]] = { numero: parseInt(s[2], 10), codigo: boton.data("codigo") };
        });

        selector.on("click", ".cabina-asiento:not(:disabled)", function () {
            var boton = $(this);
            var t = parseInt(boton.data("tramo"), 10);
            var p = activo();
            var numero = parseInt(boton.data("numero"), 10);
            // Si el asiento ya es de otro pasajero en este tramo, no se repite
            for (var q = 1; q <= pasajeros; q++) {
                var e = elegidos[q + "-" + t];
                if (q !== p && e && e.numero === numero) {
                    anunciar("El asiento " + boton.data("codigo") + " ya está elegido para el Pasajero " + q + ".");
                    return;
                }
            }
            elegidos[p + "-" + t] = { numero: numero, codigo: boton.data("codigo") };
            anunciar("Asiento " + boton.data("codigo") + " seleccionado para Pasajero " + p + ".");
            // Pasa al siguiente pasajero que aun no tiene asiento en este tramo
            for (var siguiente = 1; siguiente <= pasajeros; siguiente++) {
                if (!elegidos[siguiente + "-" + t]) { $("#activo-" + siguiente).prop("checked", true); break; }
            }
            pintar();
        });

        $("[data-quitar-seleccion]").on("click", function () {
            var p = activo();
            for (var t = 1; t <= tramos; t++) delete elegidos[p + "-" + t];
            anunciar("Se quitó la selección del Pasajero " + p + ".");
            pintar();
        });

        pintar();
    }

    // ---------- Pago simulado ----------
    // Solo digitos en el numero y el codigo; el largo depende de la marca elegida (catalogo MarcaTarjeta)
    $("input[data-solo-digitos]").on("input", function () {
        var limpio = this.value.replace(/[^0-9]/g, "");
        if (this.id === "numeroTarjeta") {
            var marca = $("input[name=marcaTarjeta]:checked");
            var largo = parseInt(marca.data("longitud"), 10) || 19;
            limpio = limpio.slice(0, largo);
            this.value = limpio.replace(/(.{4})/g, "$1 ").trim(); // grupos de 4
        } else {
            this.value = limpio.slice(0, parseInt($(this).attr("maxlength"), 10) || 4);
        }
    });
    $("#vencimiento").on("input", function () {
        var d = this.value.replace(/[^0-9]/g, "").slice(0, 4);
        this.value = d.length > 2 ? d.slice(0, 2) + "/" + d.slice(2) : d;
    });
    $("input[name=marcaTarjeta]").on("change", function () {
        var m = $(this);
        $("#codigoSeguridad").attr("maxlength", m.data("codigo") || 4).val("");
        $("#ayudaNumero").text("Solo números · " + m.data("longitud") + " dígitos para " + m.data("texto") + ".");
        $("#ayudaCodigo").text(m.data("codigo") + " dígitos");
        $("#numeroTarjeta").trigger("input");
    });
    $("#abrirConfirmarPago").on("click", function () {
        var form = $("#formPago");
        if (form.valid && !form.valid()) return;
        if (!$("input[name=metodoPago]:checked").length || !$("input[name=marcaTarjeta]:checked").length) {
            $("#formPago [data-valmsg-for=marcaTarjeta]").text("Seleccione el método y la marca de la tarjeta.");
            return;
        }
        var numero = $("#numeroTarjeta").val().replace(/ /g, "");
        $("#resumenMetodo").text($("input[name=metodoPago]:checked").next("label").text() + " · " +
            $("input[name=marcaTarjeta]:checked").data("texto") + " **** " + numero.slice(-4));
        bootstrap.Modal.getOrCreateInstance(document.getElementById("modalConfirmarPago")).show();
    });

    // ---------- Confirmacion antes de enviar (eliminar un rol, etc.) ----------
    // <form data-confirmar="¿Seguro de eliminar este rol?">
    $("form[data-confirmar]").on("submit", function (e) {
        if (!window.confirm($(this).data("confirmar"))) {
            e.preventDefault();
        }
    });
});
