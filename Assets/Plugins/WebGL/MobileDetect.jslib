mergeInto(LibraryManager.library, {
    BoatGame_IsMobileBrowser: function () {
        try {
            var ua = navigator.userAgent || "";
            if (/Mobi|Android|iPhone|iPad|iPod|BlackBerry|IEMobile|Opera Mini/i.test(ua)) {
                return 1;
            }
            if (navigator.maxTouchPoints && navigator.maxTouchPoints > 1 && window.innerWidth <= 1366) {
                return 1;
            }
            if (window.matchMedia && window.matchMedia("(pointer: coarse)").matches) {
                return 1;
            }
        } catch (e) {}
        return 0;
    }
});
