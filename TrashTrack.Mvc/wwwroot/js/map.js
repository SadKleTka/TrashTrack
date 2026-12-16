// Карта Тазалыка для сотрудников (2ГИС MapGL).
// Площадка — метка-капля цвета заполненности; нажал → карточка справа и маршрут от водителя.
// «Построить маршрут» — порядок объезда всех полных считает сервер (коммивояжёр + 2-opt), линию по дорогам строит 2ГИС.
(() => {
    if (!TT.token()) return; // без входа на странице только замок

    const $ = id => document.getElementById(id);
    const REFRESH_MS = 10000;

    let map = null;
    let bins = [];
    let knownPickup = null;
    const markers = new Map();
    let selectedId = null;
    let me = null;          // где водитель: { latitude, longitude }
    let meMarker = null;
    let routeLayers = [];
    let routeOrder = null;  // площадки в порядке объезда, пока маршрут на карте

    // --- Вид площадки ---
    function statusOf(bin) {
        return TT.STATUS[bin.status] || TT.STATUS.Unknown;
    }

    // Срочно: переполнен, мусор вокруг или по графику мэрии машина сюда сегодня не едет
    function isUrgent(bin) {
        return bin.status === 'Overflow' || bin.hasGarbageNearby || bin.offSchedule;
    }

    function group(bin) {
        if (bin.status === 'Overflow') return 'overflow';
        if (bin.status === 'Full') return 'full';
        return 'normal';
    }

    function shortId(bin) {
        // Последние символы: у id, созданных по времени (Guid v7), начало у всех одинаковое
        return bin.id.replace(/-/g, '').slice(-4).toUpperCase();
    }

    function areaText(bin) {
        const s = bin.schedule;
        return [s && s.livingArea, s && s.district].filter(Boolean).join(', ');
    }

    // Метка-капля с баком внутри; срочная — с красным «!» сбоку
    function pinIcon(color, urgent, selected) {
        const svg = `<svg xmlns="http://www.w3.org/2000/svg" width="48" height="60" viewBox="0 0 48 60">
            ${selected ? `<circle cx="22" cy="22" r="21" fill="${color}" opacity=".22"/>` : ''}
            <path d="M22 58S40 37.5 40 22.5C40 12.3 32 4 22 4S4 12.3 4 22.5C4 37.5 22 58 22 58Z" fill="${color}" stroke="#fff" stroke-width="3"/>
            <circle cx="22" cy="22" r="11" fill="#fff"/>
            <g fill="none" stroke="${color}" stroke-width="2.2" stroke-linecap="round" stroke-linejoin="round">
                <path d="M16.5 18h11M19.5 18v-2h5v2M17.8 18l.8 10h6.8l.8-10"/>
            </g>
            ${urgent ? `<circle cx="38" cy="10" r="8" fill="#dc2626" stroke="#fff" stroke-width="2"/><path d="M38 6v5M38 14v.1" stroke="#fff" stroke-width="2.4" stroke-linecap="round"/>` : ''}
        </svg>`;
        return 'data:image/svg+xml;charset=utf-8,' + encodeURIComponent(svg);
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
            zoomControl: false,
        });
    }

    function showMapMessage(text) {
        $('map-message').textContent = text;
        $('map-message').hidden = false;
    }

    $('zoom-in').addEventListener('click', () => map && map.setZoom(map.getZoom() + 1));
    $('zoom-out').addEventListener('click', () => map && map.setZoom(map.getZoom() - 1));
    $('locate-me').addEventListener('click', async () => {
        if (!map) return;
        if (!me) {
            try {
                const p = await TT.locate();
                me = { latitude: p.latitude, longitude: p.longitude };
                drawMe();
            } catch (e) {
                TT.toast(e.message, 'error');
                return;
            }
        }
        map.setCenter([me.longitude, me.latitude]);
        map.setZoom(15);
    });

    // --- Геолокация водителя ---
    function drawMe() {
        if (!map || !me) return;
        const coordinates = [me.longitude, me.latitude];
        if (meMarker) {
            meMarker.setCoordinates(coordinates);
        } else {
            meMarker = new mapgl.CircleMarker(map, {
                coordinates, radius: 9, color: '#2563eb', strokeWidth: 3, strokeColor: '#ffffff', zIndex: 10,
            });
        }
    }

    function watchMe() {
        if (!navigator.geolocation) return;
        navigator.geolocation.watchPosition(p => {
            me = { latitude: p.coords.latitude, longitude: p.coords.longitude };
            drawMe();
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
            TT.toast('Не удалось загрузить площадки: ' + e.message, 'error');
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
        TT.setBellDot(pickup.length > 0);

        $('s-total').textContent = bins.length;
        $('s-overflow').textContent = bins.filter(b => group(b) === 'overflow').length;
        $('s-full').textContent = bins.filter(b => group(b) === 'full').length;
        $('s-normal').textContent = bins.filter(b => group(b) === 'normal').length;

        fillDistricts();
        render();
        if (selectedId) {
            const selected = bins.find(b => b.id === selectedId);
            if (selected) renderDetail(selected);
        }
    }

    function fillDistricts() {
        const select = $('f-district');
        const current = select.value;
        const districts = [...new Set(bins.map(b => b.schedule && b.schedule.district).filter(Boolean))].sort();
        select.innerHTML = '<option value="">Все районы</option>' +
            districts.map(d => `<option value="${TT.esc(d)}">${TT.esc(d)}</option>`).join('');
        select.value = districts.includes(current) ? current : '';
    }

    // --- Фильтры ---
    function visible(bin) {
        const g = group(bin);
        if (g === 'overflow' && !$('f-overflow').checked) return false;
        if (g === 'full' && !$('f-full').checked) return false;
        if (g === 'normal' && !$('f-normal').checked) return false;

        const district = $('f-district').value;
        if (district && !(bin.schedule && bin.schedule.district === district)) return false;

        const pickup = $('f-pickup').value;
        if (pickup === 'pickup' && !bin.needsPickup) return false;
        if (pickup === 'off' && !bin.offSchedule) return false;
        if (pickup === 'today' && !(bin.schedule && bin.schedule.today)) return false;
        if (pickup === 'collected' && !(bin.collectedAt && !bin.needsPickup)) return false;

        const q = $('search').value.trim().toLowerCase();
        if (q) {
            const text = [shortId(bin), areaText(bin), bin.summary, bin.schedule && bin.schedule.text].join(' ').toLowerCase();
            if (!text.includes(q.replace(/^№\s*/, ''))) return false;
        }
        return true;
    }

    ['f-overflow', 'f-full', 'f-normal', 'f-district', 'f-pickup'].forEach(id => $(id).addEventListener('change', render));
    $('search').addEventListener('input', render);
    $('reset').addEventListener('click', () => {
        $('f-overflow').checked = true;
        $('f-full').checked = true;
        $('f-normal').checked = true;
        $('f-district').value = '';
        $('f-pickup').value = '';
        $('search').value = '';
        render();
    });

    function render() {
        renderMarkers();
        if (!routeOrder) renderList();
    }

    function binRow(b, index) {
        const status = statusOf(b);
        const lead = index != null
            ? `<span class="stop-index">${index + 1}</span>`
            : `<span class="legend-dot" style="background:${status.color}"></span>`;
        const tag = b.offSchedule ? ' · вне графика' : b.schedule && b.schedule.today ? ' · сегодня по графику' : '';
        return `<li data-id="${b.id}" class="${b.id === selectedId ? 'active' : ''}">${lead}<div>` +
            `<b>№${shortId(b)} · ${TT.esc(status.text)}${b.fillLevel != null ? ` · ${b.fillLevel}%` : ''}</b>` +
            `<small>${TT.esc(areaText(b) || b.summary)} · ${TT.timeAgo(b.lastReportAt)}${tag}</small></div></li>`;
    }

    function renderList() {
        const list = bins.filter(b => visible(b))
            .sort((a, b) => isUrgent(b) - isUrgent(a) || b.needsPickup - a.needsPickup || new Date(a.lastReportAt) - new Date(b.lastReportAt));
        $('list-title').textContent = `Площадки (${list.length})`;
        $('bin-list').innerHTML = list.length ? list.map(b => binRow(b)).join('') : '<li class="empty">Под фильтры ничего не подходит</li>';
        bindList();
    }

    function bindList() {
        $('bin-list').querySelectorAll('li[data-id]').forEach(li => li.addEventListener('click', () => select(li.dataset.id, true)));
    }

    function renderMarkers() {
        if (!map) return;
        const shown = new Set(bins.filter(b => visible(b) || b.id === selectedId).map(b => b.id));

        for (const [id, entry] of markers) {
            if (!shown.has(id)) {
                entry.marker.destroy();
                markers.delete(id);
            }
        }

        for (const bin of bins) {
            if (!shown.has(bin.id)) continue;
            const isSelected = bin.id === selectedId;
            const key = [bin.status, bin.hasGarbageNearby, bin.offSchedule, bin.latitude, bin.longitude, isSelected].join('|');
            const existing = markers.get(bin.id);
            if (existing && existing.key === key) continue;
            if (existing) existing.marker.destroy();

            const big = bin.needsPickup || isSelected;
            const size = isSelected ? [52, 65] : big ? [40, 50] : [30, 38];
            const marker = new mapgl.Marker(map, {
                coordinates: [bin.longitude, bin.latitude],
                icon: pinIcon(statusOf(bin).color, isUrgent(bin), isSelected),
                size,
                anchor: [size[0] * 22 / 48, size[1] * 58 / 60],
                zIndex: isSelected ? 9 : isUrgent(bin) ? 4 : big ? 3 : 2,
            });
            marker.on('click', () => select(bin.id, false));
            markers.set(bin.id, { marker, key });
        }
    }

    // Колонка карточки меняет ширину карты — MapGL надо об этом сказать
    function resizeMap() {
        if (map && map.invalidateSize) setTimeout(() => map.invalidateSize(), 0);
    }

    // --- Карточка площадки ---
    async function select(id, fly) {
        const bin = bins.find(b => b.id === id);
        if (!bin) return;
        selectedId = id;
        renderDetail(bin);
        renderMarkers();
        if (routeOrder) $('bin-list').querySelectorAll('li').forEach(li => li.classList.toggle('active', li.dataset.id === id));
        else renderList();
        if (fly && map) map.setCenter([bin.longitude, bin.latitude]);
    }

    function closeDetail() {
        selectedId = null;
        detailKey = null;
        $('detail').hidden = true;
        $('layout').classList.add('no-detail');
        resizeMap();
        renderMarkers();
        if (!routeOrder) renderList();
    }

    function pickupChip(bin) {
        if (bin.offSchedule) return `<span class="chip chip-red">${TT.icon('alert')}Вне графика — срочно</span>`;
        if (bin.needsPickup) return '<span class="chip chip-amber">Ожидает вывоза</span>';
        if (bin.collectedAt) return `<span class="chip">Вывезено ${TT.esc(TT.timeAgo(bin.collectedAt))}</span>`;
        return '<span class="chip chip-gray">Не требуется</span>';
    }

    function scheduleShort(bin) {
        const s = bin.schedule;
        if (!s) return 'не определён';
        if (s.today) return 'Сегодня, ' + (s.hours || '');
        if (s.next) return new Date(s.next + 'T00:00:00').toLocaleDateString('ru-RU', { weekday: 'short', day: 'numeric', month: 'short' });
        return 'нет в графике';
    }

    const isPhone = () => window.matchMedia('(max-width: 860px)').matches;
    let detailKey = null;
    let detailBinId = null;

    function renderDetail(bin) {
        const detail = $('detail');
        // Обновление раз в 10 секунд не должно сбрасывать прокрутку карточки, если площадка не изменилась
        const key = JSON.stringify(bin);
        if (!detail.hidden && detailKey === key) return;
        detailKey = key;
        const scrollTop = detailBinId === bin.id ? detail.scrollTop : 0;
        detailBinId = bin.id;

        const status = statusOf(bin);
        const urgent = isUrgent(bin);
        const area = areaText(bin);
        detail.innerHTML = `
            <div class="detail-handle"></div>
            <div class="detail-head">
                <span class="badge-icon ${bin.status === 'Overflow' ? 'red' : bin.status === 'Full' ? 'amber' : ''}">${TT.icon('trash')}</span>
                <h2>Площадка №${shortId(bin)}</h2>
                <button class="close" type="button" id="detail-close" aria-label="Закрыть">${TT.icon('x')}</button>
            </div>
            <div class="detail-place">${TT.icon('pin')}<div>
                <b>${TT.esc(area || 'Район не определён')}</b>
                <span>${bin.latitude.toFixed(5)}, ${bin.longitude.toFixed(5)} · <a href="${TT.twoGisPointUrl(bin.longitude, bin.latitude)}" target="_blank" rel="noopener">в 2ГИС</a></span>
            </div></div>
            <div class="detail-photo">${bin.photoUrl
                ? `<img src="${TT.esc(bin.photoUrl)}" alt="Фото площадки"><a href="${TT.esc(bin.photoUrl)}" target="_blank" rel="noopener" aria-label="Открыть фото">${TT.icon('maximize', 'ic-sm')}</a>`
                : '<div class="no-photo">Фото нет</div>'}</div>
            <div>
                <div class="muted" style="font-size:14px;font-weight:600">Заполненность</div>
                <div class="detail-fill">
                    <b style="color:${status.color}">${bin.fillLevel != null ? bin.fillLevel + '%' : '—'}</b>
                    <span class="chip ${status.chip}">${urgent && bin.status !== 'Unknown' ? TT.icon('alert') : ''}${TT.esc(status.text)}</span>
                </div>
                <div class="progress ${status.bar}" style="margin-top:10px"><i style="width:${Math.min(100, bin.fillLevel || 0)}%"></i></div>
            </div>
            <div class="info-rows">
                <div>${TT.icon('camera')}<span>Фото присылали</span><b>${bin.reportsCount} раз</b></div>
                <div>${TT.icon('clock')}<span>Последнее фото</span><b>${TT.formatDateTime(bin.lastReportAt)}</b></div>
                <div>${TT.icon('truck')}<span>Статус вывоза</span><b>${pickupChip(bin)}</b></div>
                <div>${TT.icon('calendar')}<span>Плановый вывоз</span><b>${TT.esc(scheduleShort(bin))}</b></div>
            </div>
            ${bin.schedule ? `<p class="hint">📅 ${TT.esc(bin.schedule.text)}</p>` : ''}
            <p class="hint">${TT.esc(bin.summary)}</p>
            <div class="detail-actions">
                <button class="btn btn-lg btn-block" type="button" id="detail-route">${TT.icon('navigation')}Маршрут сюда</button>
                <button class="btn btn-lg btn-block btn-outline" type="button" id="detail-collected">${TT.icon('check')}Вывезено</button>
            </div>`;
        // Фото могло пропасть с диска — вместо битой картинки показываем заглушку
        const photo = detail.querySelector('.detail-photo img');
        if (photo) photo.addEventListener('error', () => {
            photo.parentElement.innerHTML = '<div class="no-photo">Фото недоступно</div>';
        });
        const wasHidden = detail.hidden;
        detail.hidden = false;
        detail.scrollTop = wasHidden ? 0 : scrollTop;
        $('layout').classList.remove('no-detail');
        if (wasHidden) resizeMap();
        $('detail-close').addEventListener('click', closeDetail);
        $('detail-route').addEventListener('click', async () => {
            await routeTo(bin);
            // На телефоне шторка закрывает карту — убираем её, чтобы был виден маршрут
            if (isPhone()) {
                closeDetail();
                window.scrollTo({ top: 0, behavior: 'smooth' });
            }
        });
        $('detail-collected').addEventListener('click', () => collected(bin));
    }

    async function collected(bin) {
        const button = $('detail-collected');
        button.disabled = true;
        try {
            const data = await TT.api(`/api/Bin/${bin.id}/collected`, { method: 'POST' });
            TT.toast(data.message, 'ok');
            clearRoute();
            closeDetail();
            await loadBins();
        } catch (e) {
            TT.toast(e.message, 'error');
            button.disabled = false;
        }
    }

    // --- Маршруты ---
    function clearRoute() {
        routeLayers.forEach(l => l.destroy());
        routeLayers = [];
        routeOrder = null;
        $('route-info').hidden = true;
        $('route-clear').hidden = true;
        renderList();
    }

    function drawRoute(route, message) {
        routeLayers.forEach(l => l.destroy());
        routeLayers = [];
        if (!map || !route || route.geometry.length < 2) return;

        // Белая подложка под синей линией — линию видно на любой подложке карты
        routeLayers.push(new mapgl.Polyline(map, { coordinates: route.geometry, width: 10, color: '#ffffff', zIndex: 4 }));
        routeLayers.push(new mapgl.Polyline(map, {
            coordinates: route.geometry, width: 6, color: route.byRoads ? '#2563eb' : '#64748b', zIndex: 5,
        }));

        // Номера остановок по порядку объезда
        if (route.stops.length > 1) {
            route.stops.forEach((stop, i) => routeLayers.push(new mapgl.HtmlMarker(map, {
                coordinates: [stop.longitude, stop.latitude],
                html: `<div class="stop-number">${i + 1}</div>`,
                anchor: [12, 72],
                zIndex: 11,
            })));
        }
        if (route.finish) {
            routeLayers.push(new mapgl.HtmlMarker(map, {
                coordinates: [route.finish.longitude, route.finish.latitude],
                html: '<div class="stop-finish">Полигон ТБО</div>',
                anchor: [44, 14],
                zIndex: 11,
            }));
        }

        const lons = route.geometry.map(p => p[0]);
        const lats = route.geometry.map(p => p[1]);
        map.fitBounds({ southWest: [Math.min(...lons), Math.min(...lats)], northEast: [Math.max(...lons), Math.max(...lats)] },
            { padding: { top: 110, bottom: 120, left: 60, right: 80 } });

        const km = (route.distanceMeters / 1000).toFixed(1);
        const minutes = Math.round(route.durationSeconds / 60);
        $('route-info').hidden = false;
        $('route-info').innerHTML = `<b>${km} км · ~${minutes} мин</b>` +
            (route.stops.length > 1 ? `<span>Остановок: ${route.stops.length}${route.finish ? ' → полигон ТБО' : ''}</span>` : '') +
            `<small>${TT.esc(message)}${me ? '' : ' · старт от автобазы (нет геолокации)'}</small>`;
        $('route-clear').hidden = false;
        // На телефоне панель с длиной маршрута ниже карты — дублируем коротко
        if (isPhone()) TT.toast(`Маршрут: ${km} км · ~${minutes} мин`, 'ok');
    }

    async function routeTo(bin) {
        try {
            const data = await TT.api(`/api/Route/to/${bin.id}${fromQuery()}`);
            routeOrder = null;
            drawRoute(data.route, data.message);
            renderList();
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
            drawRoute(data.route, data.message);
            // Список — в порядке объезда
            routeOrder = data.route.stops;
            $('list-title').textContent = `Порядок объезда (${routeOrder.length})`;
            $('bin-list').innerHTML = routeOrder.map((b, i) => binRow(b, i)).join('');
            bindList();
            // На телефоне кнопка ниже карты — поднимаемся к карте, чтобы был виден маршрут
            if (isPhone()) window.scrollTo({ top: 0, behavior: 'smooth' });
        } catch (e) {
            TT.toast('Маршрут не построен: ' + e.message, 'error');
        } finally {
            button.disabled = false;
        }
    });

    $('route-clear').addEventListener('click', clearRoute);

    // --- Старт ---
    (async () => {
        map = await createMap();
        watchMe();
        await loadBins();
        setInterval(loadBins, REFRESH_MS);
    })();
})();
