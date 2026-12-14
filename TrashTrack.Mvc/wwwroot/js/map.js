// Карта 2ГИС MapGL, ограниченная фрагментом Бишкека. Глобальный объект TTMap.
// Настройки (ключ, центр, границы) приходят с сервера: GET /api/Map/config
const TTMap = (() => {
    function showMessage(messageEl, text) {
        messageEl.textContent = text;
        messageEl.hidden = false;
    }

    async function create(containerId, messageId) {
        const messageEl = document.getElementById(messageId);

        if (typeof mapgl === 'undefined') {
            showMessage(messageEl, 'Не удалось загрузить скрипт 2ГИС MapGL (https://mapgl.2gis.com/api/js/v1).');
            return null;
        }

        let cfg;
        try {
            cfg = await TT.api('/api/Map/config');
        } catch (e) {
            showMessage(messageEl, 'Не удалось получить настройки карты: ' + e.message);
            return null;
        }

        if (!cfg.key) {
            showMessage(messageEl, 'Ключ 2ГИС не задан. Впишите демо-ключ в appsettings.json → TwoGis:ApiKey и перезапустите сайт.');
            return null;
        }

        const map = new mapgl.Map(containerId, {
            key: cfg.key,
            center: cfg.center,
            zoom: cfg.zoom,
            minZoom: cfg.minZoom,
            maxBounds: cfg.maxBounds,
        });

        // Рамка разрешённой области, чтобы было видно границы фрагмента
        const sw = cfg.maxBounds.southWest;
        const ne = cfg.maxBounds.northEast;
        new mapgl.Polyline(map, {
            coordinates: [sw, [ne[0], sw[1]], ne, [sw[0], ne[1]], sw],
            width: 3,
            color: '#16a34a',
        });

        return map;
    }

    return { create };
})();
