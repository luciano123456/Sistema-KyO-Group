(function () {
    var KEY = "kyo_modal_place";

    function read() {
        try {
            var saved = localStorage.getItem(KEY);
            if (saved === "left" || saved === "center" || saved === "right") return saved;
        } catch (e) { }
        return "right";
    }

    function apply(place, save) {
        var v = place === "left" || place === "center" ? place : "right";
        if (v === "right") delete document.documentElement.dataset.kyoModal;
        else document.documentElement.dataset.kyoModal = v;
        if (save) {
            try { localStorage.setItem(KEY, v); } catch (e) { }
        }
        document.querySelectorAll(".modal.show .modal-dialog").forEach(function (dialog) {
            dialog.style.animation = "none";
            void dialog.offsetWidth;
            dialog.style.animation = "";
        });
    }

    apply(read(), false);

    window.KyoModalPlace = {
        get: read,
        set: function (place) { apply(place, true); }
    };
})();
