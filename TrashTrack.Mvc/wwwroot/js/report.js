// Страница «Сообщить о баке»: камера + геолокация или готовое фото + ссылка 2ГИС
(() => {
    const $ = id => document.getElementById(id);

    // --- Вкладки ---
    document.querySelectorAll('.tab').forEach(tab => tab.addEventListener('click', () => {
        document.querySelectorAll('.tab').forEach(t => t.classList.toggle('active', t === tab));
        $('tab-camera').hidden = tab.dataset.tab !== 'camera';
        $('tab-upload').hidden = tab.dataset.tab !== 'upload';
        if (tab.dataset.tab !== 'camera') stopCamera();
    }));

    // --- Результат с проверками ---
    const CHECK_ICON = { Passed: '✓', Failed: '✗', Info: 'i' };

    function showResult(data) {
        const result = data.result || {};
        const summary = $('result-summary');
        summary.hidden = false;
        summary.className = 'summary ' + (data.state ? 'summary-ok' : 'summary-overflow');

        const ai = result.analysis;
        let html = `<strong>${TT.esc(data.message)}</strong>`;
        if (ai && ai.status !== 'Unknown') {
            html += `<span>${TT.esc(TT.STATUS[ai.status]?.text || ai.status)}` +
                (ai.fillLevel != null ? ` · ~${ai.fillLevel}%` : '') + '</span>';
        }
        if (result.bin) {
            html += `<small><a href="${TT.twoGisPointUrl(result.bin.longitude, result.bin.latitude)}" target="_blank" rel="noopener">Точка в 2ГИС</a>` +
                (result.isNewBin ? ' · новая площадка' : ` · фото площадки: ${result.bin.reportsCount}`) + '</small>';
        }
        summary.innerHTML = html;

        $('result-empty').hidden = true;
        $('checks').innerHTML = (result.checks || []).map(c =>
            `<li class="check check-${c.state.toLowerCase()}"><i>${CHECK_ICON[c.state] || ''}</i>` +
            `<div><b>${TT.esc(c.name)}</b><span>${TT.esc(c.detail)}</span></div></li>`).join('');
    }

    function showError(message) {
        showResult({ state: false, message, result: {} });
    }

    // --- Камера + геолокация ---
    const video = $('video');
    const shot = $('shot');
    let position = null;
    let watchId = null;
    let photo = null;

    function setGeo(text, kind) {
        const el = $('geo-status');
        el.textContent = text;
        el.className = 'status-line' + (kind ? ' status-' + kind : '');
    }

    // График подворового вывоза Тазалыка там, где стоит человек (спрашиваем один раз)
    let scheduleAsked = false;
    async function showSchedule(p) {
        if (scheduleAsked) return;
        scheduleAsked = true;
        const el = $('schedule-status');
        try {
            const data = await TT.api(`/api/Schedule?latitude=${p.latitude}&longitude=${p.longitude}`);
            el.textContent = 'График Тазалыка: ' + data.message;
            el.className = 'status-line' + (data.schedule && data.schedule.today ? ' status-ok' : '');
        } catch (e) {
            el.textContent = 'График Тазалыка не определён: ' + e.message;
            el.className = 'status-line status-warn';
        }
        el.hidden = false;
    }

    function watchGeo() {
        if (!navigator.geolocation) {
            setGeo('Браузер не умеет определять местоположение', 'error');
            return;
        }
        setGeo('Определяем местоположение…');
        watchId = navigator.geolocation.watchPosition(p => {
            position = { latitude: p.coords.latitude, longitude: p.coords.longitude, accuracy: p.coords.accuracy };
            const good = position.accuracy <= 100;
            setGeo(`Геолокация: ±${Math.round(position.accuracy)} м` + (good ? '' : ' — неточно, выйдите на открытое место'), good ? 'ok' : 'warn');
            if (good) showSchedule(position);
        }, e => setGeo(e.code === 1
            ? 'Доступ к местоположению запрещён — без него фото не примут'
            : 'Не удалось определить местоположение: ' + e.message, 'error'),
        { enableHighAccuracy: true, maximumAge: 5000, timeout: 30000 });
    }

    function stopCamera() {
        TTCamera.stop(video);
        if (watchId != null) navigator.geolocation.clearWatch(watchId);
        watchId = null;
        $('camera-placeholder').hidden = false;
        $('camera-start').hidden = false;
        ['camera-shoot', 'camera-send', 'camera-retake'].forEach(id => $(id).hidden = true);
        video.hidden = false;
        shot.hidden = true;
    }

    $('camera-start').addEventListener('click', async () => {
        try {
            await TTCamera.start(video);
        } catch (e) {
            showError(e.message);
            return;
        }
        watchGeo();
        $('camera-placeholder').hidden = true;
        $('camera-start').hidden = true;
        $('camera-shoot').hidden = false;
    });

    $('camera-shoot').addEventListener('click', async () => {
        photo = await TTCamera.capture(video, 1600);
        shot.src = URL.createObjectURL(photo);
        shot.hidden = false;
        video.hidden = true;
        $('camera-shoot').hidden = true;
        $('camera-send').hidden = false;
        $('camera-retake').hidden = false;
    });

    $('camera-retake').addEventListener('click', () => {
        photo = null;
        shot.hidden = true;
        video.hidden = false;
        $('camera-shoot').hidden = false;
        $('camera-send').hidden = true;
        $('camera-retake').hidden = true;
    });

    $('camera-send').addEventListener('click', async () => {
        if (!photo) return;
        if (!position) {
            showError('Ещё нет геолокации. Разрешите доступ к местоположению и подождите пару секунд');
            return;
        }

        const button = $('camera-send');
        button.disabled = true;
        button.textContent = 'ИИ смотрит на фото…';
        const form = new FormData();
        form.append('photo', photo, 'camera.jpg');
        form.append('latitude', position.latitude);
        form.append('longitude', position.longitude);
        form.append('accuracy', position.accuracy);
        try {
            showResult(await TT.api('/api/Report/camera', { method: 'POST', body: form }));
        } catch (e) {
            showError(e.message);
        } finally {
            button.disabled = false;
            button.textContent = 'Отправить';
        }
    });

    // --- Готовое фото + ссылка 2ГИС ---
    $('upload-photo').addEventListener('change', () => {
        const file = $('upload-photo').files[0];
        $('upload-text').textContent = file ? file.name : 'Нажмите, чтобы выбрать фото';
    });

    $('upload-form').addEventListener('submit', async e => {
        e.preventDefault();
        const file = $('upload-photo').files[0];
        if (!file) {
            showError('Выберите фото');
            return;
        }

        const button = $('upload-send');
        button.disabled = true;
        button.textContent = 'Проверяем…';
        const form = new FormData();
        // Отправляем файл как есть: если пережать его в браузере, пропадёт геометка
        form.append('photo', file);
        form.append('twoGisLink', $('upload-link').value.trim());
        try {
            showResult(await TT.api('/api/Report/upload', { method: 'POST', body: form }));
        } catch (ex) {
            showError(ex.message);
        } finally {
            button.disabled = false;
            button.textContent = 'Отправить';
        }
    });
})();
