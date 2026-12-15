// Карта мусоровоза для сотрудников Тазалыка (2ГИС MapGL).
// Полный бак — капля (метка) на карте; нажал на каплю → маршрут от водителя до бака.
// «Маршрут по всем полным» — порядок объезда считает сервер (коммивояжёр + 2-opt), линию по дорогам строит 2ГИС.
(() => {
    if (!TT.requireAuth()) return;

    const $ = id => document.getElementById(id);
    const REFRESH_MS = 10000;
    const ROLE_TEXT = { Driver: 'Водитель мусоровоза', Dispatcher: 'Диспетчер', Admin: 'Администратор' };

    let map = null;
    let bins = [];
    let knownPickup = null;
    const markers = new Map();
    let selectedId = null;
    let me = null;          // где водитель: { latitude, longitude }
    let meMarker = null;
    let routeLayers = [];
    let orderActive = false; // в списке сейчас порядок объезда — не перерисовываем его при обновлении

    // --- Капля «наоборот» (метка) нужного цвета ---
    function dropIcon(color, urgent) {
        const svg = `<svg xmlns="http://www.w3.org/2000/svg" width="40" height="52" viewBox="0 0 40 52">
            <path d="M20 51C20 51 37 30.5 37 18.5C37 8.8 29.4 1 20 1S3 8.8 3 18.5C3 30.5 20 51 20 51Z"
                  fill="${color}" stroke="#fff" stroke-width="2.5"/>
            <circle cx="20" cy="18.5" r="${urgent ? 8 : 6.5}" fill="#fff"/>
            ${urgent ? `<text x="20" y="23" font-family="Arial" font-size="13" font-weight="bold" text-anchor="middle" fill="${color}">!</text>` : ''}
        </svg>`;
        return 'data:image/svg+xml;charset=utf-8,' + encodeURIComponent(svg);
    }

    function statusOf(bin) {
        return TT.STATUS[bin.status] || TT.STATUS.Unknown;
    }

    // Срочно: переполнен, мусор вокруг или по графику мэрии машина сюда сегодня не едет (внеплановый выезд)
    function isUrgent(bin) {
        return bin.status === 'Overflow' || bin.hasGarbageNearby || bin.offSchedule;
    }

    // Пометка по графику подворового вывоза Тазалыка
    function scheduleTag(bin) {
        if (!bin.schedule || bin.schedule.today == null) return '';
        return bin.schedule.today ? ' · сегодня по графику' : ' · вне графика';
    }

    // --- Карта ---
    async function createMap() {
        if (typeof mapgl === 'undefined') {
            showMapMessage('Не удалось загрузить скрипт 2ГИС MapGL (https://mapgl.2gis.com/api/js/v1).');
            return null;
        }
        let cfg;
        try {
            cfg = await TT.api('/api/Map/config');
        } catch (e) {
            showMapMessage('Не удалось получить настройки карты: ' + e.message);
            return null;
        }
        if (!cfg.key) {
            showMapMessage('Ключ 2ГИС не задан. Впишите его в appsettings.Local.json → TwoGis:ApiKey и перезапустите сайт.');
            return null;
        }
        return new mapgl.Map('map', {
            key: cfg.key,
            center: cfg.center,
            zoom: cfg.zoom,
            minZoom: cfg.minZoom,
            maxBounds: cfg.maxBounds,
        });
    }

    function showMapMessage(text) {
        $('map-message').textContent = text;
        $('map-message').hidden = false;
    }

    // --- Кто вошёл ---
    async function loadMe() {
        try {
            const data = await TT.api('/api/Auth/me');
            $('user-name').textContent = data.user.fullName || data.user.username;
            $('user-role').textContent = ROLE_TEXT[data.user.role] || data.user.role;
        } catch { /* 401 уже увёл на вход */ }
    }
    $('logout').addEventListener('click', TT.logout);

    // --- Геолокация водителя ---
    function watchMe() {
        if (!navigator.geolocation) return;
        navigator.geolocation.watchPosition(p => {
            me = { latitude: p.coords.latitude, longitude: p.coords.longitude };
            if (!map) return;
            const coordinates = [me.longitude, me.latitude];
            if (meMarker) {
                meMarker.setCoordinates(coordinates);
            } else {
                meMarker = new mapgl.CircleMarker(map, {
                    coordinates, radius: 9, color: '#2563eb', strokeWidth: 3, strokeColor: '#ffffff', zIndex: 10,
                });
            }
        }, () => { /* без геолокации маршрут строится от автобазы */ }, { enableHighAccuracy: true, maximumAge: 10000 });
    }

    function fromQuery() {
        return me ? `?latitude=${me.latitude}&longitude=${me.longitude}` : '';
    }

    // --- Площадки ---
    async function loadBins() {
        let data;
        try {
            data = await TT.api('/api/Bin');
        } catch (e) {
            $('stats').textContent = 'Не удалось загрузить площадки: ' + e.message;
            return;
        }
        bins = data.bins;

        const pickup = bins.filter(b => b.needsPickup);
        // Новые полные баки с прошлого обновления — сообщаем водителю
        if (knownPickup) {
            const fresh = pickup.filter(b => !knownPickup.has(b.id));
            if (fresh.length) TT.toast(`Новых полных баков: ${fresh.length}`, 'warn');
        }
        knownPickup = new Set(pickup.map(b => b.id));

        const urgent = pickup.filter(isUrgent).length;
        const planned = pickup.filter(b => b.schedule && b.schedule.today).length;
        const offSchedule = pickup.filter(b => b.offSchedule).length;
        $('stats').innerHTML = `Ждут мусоровоз: <b>${pickup.length}</b>` + (urgent ? ` · срочно: <b class="text-red">${urgent}</b>` : '') +
            (planned || offSchedule ? `<small>По графику сегодня: ${planned} · вне графика: ${offSchedule}</small>` : '') +
            `<small>Обновлено ${new Date().toLocaleTimeString('ru-RU')}</small>`;

        if (!orderActive) renderList(pickup);
        renderMarkers();
        if (selectedId) {
            const selected = bins.find(b => b.id === selectedId);
            if (selected) renderCard(selected);
        }
    }

    function renderList(pickup) {
        const sorted = [...pickup].sort((a, b) => isUrgent(b) - isUrgent(a) || new Date(a.lastReportAt) - new Date(b.lastReportAt));
        $('bin-list').innerHTML = sorted.length
            ? sorted.map(b => `<li data-id="${b.id}" class="${b.id === selectedId ? 'active' : ''}">
                    <i style="background:${statusOf(b).color}"></i>
                    <div><b>${TT.esc(statusOf(b).text)}${b.fillLevel != null ? ` · ${b.fillLevel}%` : ''}</b>
                    <small>${TT.esc(b.summary)} · ${TT.timeAgo(b.lastReportAt)}${scheduleTag(b)}</small></div></li>`).join('')
            : '<li class="empty">Полных баков нет 🎉</li>';
        $('bin-list').querySelectorAll('li[data-id]').forEach(li => li.addEventListener('click', () => select(li.dataset.id, true)));
    }

    function renderMarkers() {
        if (!map) return;
        const showAll = $('show-all').checked;
        const visible = new Set(bins.filter(b => showAll || b.needsPickup).map(b => b.id));

        for (const [id, entry] of markers) {
            if (!visible.has(id)) {
                entry.marker.destroy();
                markers.delete(id);
            }
        }

        for (const bin of bins) {
            if (!visible.has(bin.id)) continue;
            const key = bin.status + bin.hasGarbageNearby + bin.offSchedule + bin.latitude + bin.longitude;
            const existing = markers.get(bin.id);
            if (existing && existing.key === key) continue;
            if (existing) existing.marker.destroy();

            const big = bin.needsPickup;
            const marker = new mapgl.Marker(map, {
                coordinates: [bin.longitude, bin.latitude],
                icon: dropIcon(statusOf(bin).color, isUrgent(bin)),
                size: big ? [40, 52] : [26, 34],
                anchor: big ? [20, 52] : [13, 34],
                zIndex: big ? (isUrgent(bin) ? 3 : 2) : 1,
            });
            marker.on('click', () => select(bin.id, false));
            markers.set(bin.id, { marker, key });
        }
    }

    $('show-all').addEventListener('change', renderMarkers);

    // Нажали на каплю или строку списка: карточка площадки и маршрут до неё
    async function select(id, fly) {
        const bin = bins.find(b => b.id === id);
        if (!bin) return;
        selectedId = id;
        renderCard(bin);
        renderList(bins.filter(b => b.needsPickup));
        if (fly && map) map.setCenter([bin.longitude, bin.latitude]);
        await routeTo(bin);
    }

    function renderCard(bin) {
        const status = statusOf(bin);
        $('bin-card').hidden = false;
        $('bin-card').innerHTML = `
            ${bin.photoUrl ? `<img src="${TT.esc(bin.photoUrl)}" alt="Фото площадки">` : ''}
            <div class="bin-card-body">
                <b style="color:${status.color}">${TT.esc(status.text)}${bin.fillLevel != null ? ` · ~${bin.fillLevel}%` : ''}</b>
                <span>${TT.esc(bin.summary)}</span>
                <small>Фото: ${TT.timeAgo(bin.lastReportAt)} · всего ${bin.reportsCount}
                    ${bin.collectedAt ? ` · вывозили ${TT.timeAgo(bin.collectedAt)}` : ' · отметок о вывозе нет'}</small>
                ${bin.schedule ? `<small>📅 ${TT.esc(bin.schedule.text)}</small>` : ''}
                <div class="row">
                    <button class="btn btn-small" id="card-route" type="button">Маршрут сюда</button>
                    <button class="btn btn-small btn-ghost" id="card-collected" type="button">✓ Вывезено</button>
                    <a class="btn btn-small btn-ghost" href="${TT.twoGisPointUrl(bin.longitude, bin.latitude)}" target="_blank" rel="noopener">2ГИС</a>
                </div>
            </div>`;
        $('card-route').addEventListener('click', () => routeTo(bin));
        $('card-collected').addEventListener('click', () => collected(bin));
    }

    async function collected(bin) {
        try {
            const data = await TT.api(`/api/Bin/${bin.id}/collected`, { method: 'POST' });
            TT.toast(data.message, 'ok');
            clearRoute();
            $('bin-card').hidden = true;
            selectedId = null;
            await loadBins();
        } catch (e) {
            TT.toast(e.message, 'error');
        }
    }

    // --- Маршруты ---
    function clearRoute() {
        routeLayers.forEach(l => l.destroy());
        routeLayers = [];
        orderActive = false;
        $('route-info').hidden = true;
        $('route-clear').hidden = true;
    }

    function drawRoute(route, message) {
        clearRoute();
        if (!map || !route || route.geometry.length < 2) return;

        // Белая подложка под синей линией — линию видно на любой подложке карты
        routeLayers.push(new mapgl.Polyline(map, { coordinates: route.geometry, width: 9, color: '#ffffff', zIndex: 4 }));
        routeLayers.push(new mapgl.Polyline(map, {
            coordinates: route.geometry, width: 5, color: route.byRoads ? '#2563eb' : '#64748b', zIndex: 5,
        }));

        // Номера остановок по порядку объезда
        if (route.stops.length > 1) {
            route.stops.forEach((stop, i) => routeLayers.push(new mapgl.HtmlMarker(map, {
                coordinates: [stop.longitude, stop.latitude],
                html: `<div class="stop-number">${i + 1}</div>`,
                anchor: [11, 66],
                zIndex: 6,
            })));
        }
        if (route.finish) {
            routeLayers.push(new mapgl.HtmlMarker(map, {
                coordinates: [route.finish.longitude, route.finish.latitude],
                html: '<div class="stop-finish">Полигон ТБО</div>',
                anchor: [40, 14],
                zIndex: 6,
            }));
        }

        const lons = route.geometry.map(p => p[0]);
        const lats = route.geometry.map(p => p[1]);
        map.fitBounds({ southWest: [Math.min(...lons), Math.min(...lats)], northEast: [Math.max(...lons), Math.max(...lats)] },
            { padding: { top: 60, bottom: 60, left: 380, right: 60 } });

        const km = (route.distanceMeters / 1000).toFixed(1);
        const minutes = Math.round(route.durationSeconds / 60);
        $('route-info').hidden = false;
        $('route-info').innerHTML = `<b>${km} км · ~${minutes} мин</b>` +
            (route.stops.length > 1 ? `<span>Остановок: ${route.stops.length}${route.finish ? ' → полигон ТБО' : ''}</span>` : '') +
            `<small>${TT.esc(message)}${me ? '' : ' · старт от автобазы (нет геолокации)'}</small>`;
        $('route-clear').hidden = false;
    }

    async function routeTo(bin) {
        try {
            const data = await TT.api(`/api/Route/to/${bin.id}${fromQuery()}`);
            drawRoute(data.route, data.message);
        } catch (e) {
            TT.toast('Маршрут не построен: ' + e.message, 'error');
        }
    }

    $('route-all').addEventListener('click', async () => {
        const button = $('route-all');
        button.disabled = true;
        try {
            const data = await TT.api('/api/Route/optimal' + fromQuery());
            if (!data.route || !data.route.stops.length) {
                TT.toast(data.message, 'ok');
                return;
            }
            selectedId = null;
            $('bin-card').hidden = true;
            drawRoute(data.route, data.message);
            // Список — в порядке объезда
            orderActive = true;
            const order = data.route.stops;
            $('bin-list').innerHTML = order.map((b, i) => `<li data-id="${b.id}"><span class="stop-index">${i + 1}</span>
                <div><b>${TT.esc(statusOf(b).text)}${b.fillLevel != null ? ` · ${b.fillLevel}%` : ''}</b>
                <small>${TT.esc(b.summary)}</small></div></li>`).join('');
            $('bin-list').querySelectorAll('li[data-id]').forEach(li => li.addEventListener('click', () => {
                const bin = bins.find(b => b.id === li.dataset.id);
                if (bin) { selectedId = bin.id; renderCard(bin); map.setCenter([bin.longitude, bin.latitude]); }
            }));
        } catch (e) {
            TT.toast('Маршрут не построен: ' + e.message, 'error');
        } finally {
            button.disabled = false;
        }
    });

    $('route-clear').addEventListener('click', () => {
        clearRoute();
        renderList(bins.filter(b => b.needsPickup));
    });

    // --- Старт ---
    (async () => {
        loadMe();
        map = await createMap();
        watchMe();
        await loadBins();
        setInterval(loadBins, REFRESH_MS);
    })();
})();
