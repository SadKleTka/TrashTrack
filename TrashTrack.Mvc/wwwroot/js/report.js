// Страница «Сообщить о баке».
// Фото с камеры сайта → POST /api/Report/camera, место — геолокация телефона в момент съёмки.
// Готовое фото → POST /api/Report/upload, место — ссылка 2ГИС или координаты; сервер сверит их с геометкой фото.
(() => {
    const $ = id => document.getElementById(id);
    const video = $('video');
    const shot = $('shot');
    const place = $('place');
    const MAX_ACCURACY = 100;

    let source = null;      // 'file' | 'camera'
    let file = null;        // выбранный файл (отправляем как есть, чтобы не потерять геометку)
    let cameraShot = null;  // кадр с камеры
    let position = null;    // { latitude, longitude, accuracy }
    let watchId = null;

    // --- Строки состояния под полем места ---
    function line(id, iconName, text, kind = '') {
        const el = $(id);
        el.className = 'geo-line' + (kind ? ' ' + kind : '');
        el.innerHTML = TT.icon(iconName) + `<span>${TT.esc(text)}</span>`;
        el.hidden = false;
    }

    // График подворового вывоза там, где стоит человек (по одной точке спрашиваем один раз)
    let scheduleFor = null;
    async function showSchedule(p) {
        const key = p.latitude.toFixed(3) + ',' + p.longitude.toFixed(3);
        if (scheduleFor === key) return;
        scheduleFor = key;
        try {
            const data = await TT.api(`/api/Schedule?latitude=${p.latitude}&longitude=${p.longitude}`);
            line('schedule-line', 'calendar', 'График Тазалыка: ' + data.message, data.schedule && data.schedule.today ? 'ok' : '');
        } catch (e) {
            line('schedule-line', 'calendar', 'График Тазалыка не определён: ' + e.message, 'warn');
        }
    }

    function setPosition(p) {
        position = p;
        const good = p.accuracy <= MAX_ACCURACY;
        line('geo-line', 'locate', `Геолокация: ±${Math.round(p.accuracy)} м` + (good ? '' : ' — неточно, выйдите на открытое место'), good ? 'ok' : 'warn');
        if (source === 'camera') place.value = `${p.latitude.toFixed(6)}, ${p.longitude.toFixed(6)}`;
        if (good) showSchedule(p);
    }

    function watchGeo() {
        if (!navigator.geolocation) {
            line('geo-line', 'alert', 'Браузер не умеет определять местоположение', 'error');
            return;
        }
        if (watchId != null) return;
        line('geo-line', 'locate', 'Определяем местоположение…');
        watchId = navigator.geolocation.watchPosition(
            p => setPosition({ latitude: p.coords.latitude, longitude: p.coords.longitude, accuracy: p.coords.accuracy }),
            e => line('geo-line', 'alert', e.code === 1
                ? 'Доступ к местоположению запрещён — без него фото с камеры не примут'
                : 'Не удалось определить местоположение: ' + e.message, 'error'),
            { enableHighAccuracy: true, maximumAge: 5000, timeout: 30000 });
    }

    function stopGeo() {
        if (watchId != null) navigator.geolocation.clearWatch(watchId);
        watchId = null;
    }

    // --- Фото: файл, перетаскивание или камера ---
    function showMedia(tag) {
        $('drop-empty').hidden = true;
        $('media').hidden = false;
        $('media-tag').innerHTML = tag;
    }

    function setFile(f) {
        if (!f) return;
        if (!f.type.startsWith('image/')) {
            TT.toast('Это не картинка', 'error');
            return;
        }
        resetMedia();
        source = 'file';
        file = f;
        shot.src = URL.createObjectURL(f);
        shot.hidden = false;
        showMedia(TT.icon('image', 'ic-sm') + TT.esc(f.name));
        place.readOnly = false;
        $('place-hint').textContent = 'Укажите ссылку 2ГИС на это место или нажмите «Определить геолокацию», если вы сейчас рядом. ' +
            'Нужен оригинал фото с геометкой не старше 48 часов — мы сверим её с местом.';
    }

    function resetMedia() {
        TTCamera.stop(video);
        stopGeo();
        if (source === 'camera') place.value = '';
        source = null;
        file = null;
        cameraShot = null;
        video.hidden = true;
        shot.hidden = true;
        $('camera-shoot').hidden = true;
        $('media').hidden = true;
        $('drop-empty').hidden = false;
        place.readOnly = false;
        $('file-input').value = '';
    }

    $('pick-file').addEventListener('click', () => $('file-input').click());
    $('file-input').addEventListener('change', () => setFile($('file-input').files[0]));
    $('media-reset').addEventListener('click', resetMedia);

    const dropzone = $('dropzone');
    ['dragenter', 'dragover'].forEach(name => dropzone.addEventListener(name, e => { e.preventDefault(); dropzone.classList.add('drag'); }));
    ['dragleave', 'drop'].forEach(name => dropzone.addEventListener(name, e => { e.preventDefault(); dropzone.classList.remove('drag'); }));
    dropzone.addEventListener('drop', e => setFile(e.dataTransfer.files[0]));

    $('open-camera').addEventListener('click', async () => {
        resetMedia();
        try {
            await TTCamera.start(video);
        } catch (e) {
            TT.toast(e.message, 'error');
            return;
        }
        source = 'camera';
        video.hidden = false;
        $('camera-shoot').hidden = false;
        showMedia(TT.icon('video', 'ic-sm') + 'Камера');
        // Место бака — где стоит телефон: поле заполняется само
        place.readOnly = true;
        place.value = '';
        $('place-hint').textContent = 'Место бака — ваша геолокация в момент съёмки. Встаньте рядом с площадкой.';
        watchGeo();
    });

    $('camera-shoot').addEventListener('click', async () => {
        cameraShot = await TTCamera.capture(video, 1600);
        TTCamera.stop(video);
        video.hidden = true;
        shot.src = URL.createObjectURL(cameraShot);
        shot.hidden = false;
        $('camera-shoot').hidden = true;
        $('media-tag').innerHTML = TT.icon('camera', 'ic-sm') + 'Снято только что';
    });

    $('locate').addEventListener('click', async () => {
        if (source === 'camera') {
            watchGeo();
            return;
        }
        const button = $('locate');
        button.disabled = true;
        line('geo-line', 'locate', 'Определяем местоположение…');
        try {
            const p = await TT.locate();
            place.value = `${p.latitude.toFixed(6)}, ${p.longitude.toFixed(6)}`;
            setPosition(p);
        } catch (e) {
            line('geo-line', 'alert', e.message, 'error');
        } finally {
            button.disabled = false;
        }
    });

    // --- Отправка и результат ---
    $('report-form').addEventListener('submit', async e => {
        e.preventDefault();

        if (!source || (source === 'camera' && !cameraShot)) {
            showError(source === 'camera' ? 'Сначала нажмите «Сфотографировать»' : 'Выберите фото или снимите его камерой');
            return;
        }

        const form = new FormData();
        let url;
        if (source === 'camera') {
            if (!position) {
                showError('Ещё нет геолокации. Разрешите доступ к местоположению и подождите пару секунд');
                return;
            }
            url = '/api/Report/camera';
            form.append('photo', cameraShot, 'camera.jpg');
            form.append('latitude', position.latitude);
            form.append('longitude', position.longitude);
            form.append('accuracy', position.accuracy);
        } else {
            if (!place.value.trim()) {
                showError('Укажите место: ссылку 2ГИС или координаты');
                place.focus();
                return;
            }
            url = '/api/Report/upload';
            form.append('photo', file);
            form.append('twoGisLink', place.value.trim());
        }

        const button = $('submit');
        button.disabled = true;
        button.innerHTML = TT.icon('sparkles') + 'ИИ смотрит на фото…';
        try {
            showResult(await TT.api(url, { method: 'POST', body: form }));
        } catch (ex) {
            showError(ex.message);
        } finally {
            button.disabled = false;
            button.innerHTML = TT.icon('sparkles') + 'Отправить на анализ';
        }
    });

    const CHECK_ICON = { Passed: 'check', Failed: 'x', Info: 'info' };

    function showResult(data) {
        const result = data.result || {};
        const ai = result.analysis;

        const banner = $('result-banner');
        banner.className = 'result-banner' + (data.state ? '' : ' bad');
        banner.innerHTML =
            `<span class="badge-icon lg round ${data.state ? '' : 'red'}">${TT.icon(data.state ? 'check-circle' : 'x-circle')}</span>` +
            `<div><h3>${data.state ? 'Принято' : 'Фото не принято'}</h3><p>${TT.esc(data.message)}</p>` +
            (result.bin
                ? `<p><a href="${TT.twoGisPointUrl(result.bin.longitude, result.bin.latitude)}" target="_blank" rel="noopener">Точка в 2ГИС</a>` +
                  (result.isNewBin ? ' · новая площадка' : ` · фото этой площадки: ${result.bin.reportsCount}`) + '</p>'
                : '') + '</div>';

        if (ai && ai.fillLevel != null) {
            const status = TT.STATUS[ai.status] || TT.STATUS.Unknown;
            $('result-fill').hidden = false;
            $('result-fill-value').textContent = ai.fillLevel + '%';
            $('result-fill-value').style.color = status.color;
            $('result-fill-bar').className = 'progress ' + status.bar;
            $('result-fill-bar').firstElementChild.style.width = Math.min(100, ai.fillLevel) + '%';
        } else {
            $('result-fill').hidden = true;
        }

        $('checks').innerHTML = (result.checks || []).map(c =>
            `<li class="check check-${c.state.toLowerCase()}"><i>${TT.icon(CHECK_ICON[c.state] || 'info')}</i>` +
            `<div><b>${TT.esc(c.name)}</b><span>${TT.esc(c.detail)}</span></div></li>`).join('') ||
            '<li class="muted">Проверки не дошли до сервера</li>';

        $('result').hidden = false;
        $('result').scrollIntoView({ behavior: 'smooth', block: 'start' });
    }

    function showError(message) {
        showResult({ state: false, message, result: {} });
    }
})();
