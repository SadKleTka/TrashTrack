// Демо муниципальной камеры: кадр → ИИ каждые N секунд; бак заполнился → отчёт в Тазалык
(() => {
    const $ = id => document.getElementById(id);
    const video = $('video');
    const overlay = $('overlay');

    // Сколько кадров подряд статус должен держаться, чтобы ему поверить (одна ложная рамка не вызывает мусоровоз)
    const STABLE_FRAMES = 2;
    // Если бак так и стоит полный, повторно напоминаем не чаще чем раз в 15 минут
    const REMIND_MS = 15 * 60 * 1000;
    const FULL = ['Full', 'Overflow'];
    const MAX_FRAMES = 3;

    let timer = null;
    let busy = false;
    let paused = false;
    let place = null;
    let history = [];
    let stableStatus = null;
    let lastReportAt = 0;
    let frames = [];        // последние кадры: { url, result, time }
    let selected = null;    // кадр, открытый в «ИИ-наблюдении»

    setInterval(() => {
        $('clock').textContent = new Date().toLocaleString('ru-RU', { day: '2-digit', month: '2-digit', year: 'numeric', hour: '2-digit', minute: '2-digit', second: '2-digit' });
    }, 1000);

    $('name-input').addEventListener('input', () => {
        $('cam-name').textContent = $('name-input').value || 'КАМ';
    });

    function log(text, kind = '') {
        const li = document.createElement('li');
        li.className = kind ? 'log-' + kind : '';
        li.innerHTML = `<time>${new Date().toLocaleTimeString('ru-RU')}</time> ${TT.esc(text)}`;
        $('log').prepend(li);
        while ($('log').children.length > 50) $('log').lastChild.remove();
    }

    function setLive(on, text) {
        $('live-dot').classList.toggle('on', on);
        $('bar-dot').classList.toggle('on', on);
        $('live-text').textContent = text;
        $('bar-text').textContent = on ? (paused ? 'Анализ на паузе' : 'Прямая трансляция') : 'Нет сигнала';
    }

    function intervalText() {
        const seconds = Number($('interval').value) / 1000;
        return `каждые ${seconds} секунд${seconds === 2 || seconds === 4 ? 'ы' : ''}`;
    }

    // --- Включение и выключение ---
    $('start').addEventListener('click', async () => {
        try {
            await TTCamera.start(video);
        } catch (e) {
            log(e.message, 'error');
            TT.toast(e.message, 'error');
            return;
        }

        paused = false;
        $('cctv-off').hidden = true;
        $('start').hidden = true;
        $('stop').hidden = false;
        $('pause').disabled = false;
        $('refresh').disabled = false;
        setLive(true, 'Камера онлайн');
        log('Камера включена');

        // Камера стоит на месте: её координаты = координаты площадки
        $('place-text').textContent = 'Определяем место камеры…';
        try {
            place = await TT.locate();
            const coords = `${place.latitude.toFixed(5)}, ${place.longitude.toFixed(5)}`;
            $('place-text').textContent = coords;
            $('info-place').textContent = coords;
            describePlace(place);
        } catch (e) {
            $('place-text').textContent = e.message;
            log(e.message + '. Без места камера не сможет вызвать мусоровоз', 'error');
        }

        tick();
        restartTimer();
    });

    // Район и жилмассив места камеры по 2ГИС (тот же сервис, что и график вывоза)
    async function describePlace(p) {
        try {
            const data = await TT.api(`/api/Schedule?latitude=${p.latitude}&longitude=${p.longitude}`);
            const s = data.schedule;
            const text = [s && s.livingArea, s && s.district].filter(Boolean).join(', ');
            if (text) {
                $('place-text').textContent = text;
                $('info-place').textContent = text;
            }
        } catch { /* остаются координаты */ }
    }

    function restartTimer() {
        clearInterval(timer);
        timer = setInterval(tick, Number($('interval').value));
        $('info-interval').textContent = intervalText();
    }

    $('interval').addEventListener('change', () => {
        $('info-interval').textContent = intervalText();
        if (timer) restartTimer();
    });

    $('stop').addEventListener('click', () => {
        clearInterval(timer);
        timer = null;
        TTCamera.stop(video);
        $('cctv-off').hidden = false;
        $('start').hidden = false;
        $('stop').hidden = true;
        $('pause').disabled = true;
        $('refresh').disabled = true;
        setLive(false, 'Камера выключена');
        overlay.getContext('2d').clearRect(0, 0, overlay.width, overlay.height);
        history = [];
        stableStatus = null;
        log('Камера выключена');
    });

    // Кнопка прямо на окне камеры — то же, что «Включить камеру» в управлении
    $('start-overlay').addEventListener('click', () => $('start').click());

    $('pause').addEventListener('click', () => {
        paused = !paused;
        $('pause').innerHTML = TT.icon(paused ? 'play' : 'pause');
        $('pause').setAttribute('aria-label', paused ? 'Продолжить анализ' : 'Пауза анализа');
        setLive(true, paused ? 'Анализ на паузе' : 'Камера онлайн');
        log(paused ? 'Анализ на паузе' : 'Анализ продолжен');
    });

    $('refresh').addEventListener('click', () => tick(true));

    $('fullscreen').addEventListener('click', () => {
        const el = $('cctv');
        if (document.fullscreenElement) document.exitFullscreen();
        else if (el.requestFullscreen) el.requestFullscreen();
    });

    // --- Кадр → ИИ ---
    async function tick(force = false) {
        if (busy || !video.srcObject || !video.videoWidth || (paused && !force)) return;
        busy = true;
        try {
            const frame = await TTCamera.capture(video, 960, 0.8);
            const form = new FormData();
            form.append('photo', frame, 'frame.jpg');
            const data = await TT.api('/api/Analysis', { method: 'POST', body: form });
            const result = data.result;
            drawOverlay(result);
            remember(frame, result);
            await react(result, frame);
        } catch (e) {
            $('bar-text').textContent = 'Ошибка: ' + e.message;
        } finally {
            busy = false;
        }
    }

    function drawOverlay(result) {
        overlay.width = video.clientWidth;
        overlay.height = video.clientHeight;
        const ctx = overlay.getContext('2d');
        ctx.clearRect(0, 0, overlay.width, overlay.height);
        if (!result) return;

        // Видео вписано в блок с сохранением пропорций (object-fit: contain): считаем поля
        const scale = Math.min(overlay.width / result.imageWidth, overlay.height / result.imageHeight);
        ctx.save();
        ctx.translate((overlay.width - result.imageWidth * scale) / 2, (overlay.height - result.imageHeight * scale) / 2);
        TT.drawDetections(ctx, result.detections, scale, scale);
        ctx.restore();
    }

    function statusView(result) {
        if (!result) return { title: 'Нет данных', chip: 'chip-gray', text: 'Нет данных' };
        if (result.status === 'Unknown' && !result.hasGarbageNearby) {
            return result.urnCount > 0
                ? { title: 'В кадре только урна', chip: 'chip-gray', text: 'Мусоровоз не нужен' }
                : { title: 'Контейнер не найден', chip: 'chip-gray', text: 'Контейнер не найден' };
        }
        if (result.status === 'Overflow') return { title: result.fillLevel != null ? 'Контейнер переполнен' : 'Мусор вне контейнера', chip: 'chip-red', text: 'Требуется вывоз', alert: true };
        if (result.status === 'Full') return { title: 'Контейнер полный', chip: 'chip-amber', text: 'Требуется вывоз', alert: true };
        return { title: result.status === 'Half' ? 'Заполнен наполовину' : 'Контейнер почти пустой', chip: '', text: 'В норме' };
    }

    // Последние кадры и карточки справа
    function remember(blob, result) {
        const item = { url: URL.createObjectURL(blob), result, time: new Date() };
        frames.unshift(item);
        while (frames.length > MAX_FRAMES) URL.revokeObjectURL(frames.pop().url);
        select(item);
        renderFrames();

        const view = statusView(result);
        $('fill-value').textContent = result.fillLevel != null ? result.fillLevel + '%' : '—';
        $('fill-value').style.color = view.chip === 'chip-red' ? 'var(--red)' : view.chip === 'chip-amber' ? 'var(--amber-700)' : 'var(--green-950)';
        $('fill-bar').className = 'progress ' + (TT.STATUS[result.status]?.bar || '');
        $('fill-bar').firstElementChild.style.width = (result.fillLevel || 0) + '%';
        $('status-chip').className = 'chip ' + view.chip;
        $('status-chip').innerHTML = (view.alert ? TT.icon('alert') : '') + TT.esc(view.text);
        $('info-bins').textContent = result.binCount ? `${result.binCount} шт.` + (result.urnCount ? `, урн: ${result.urnCount}` : '') : (result.urnCount ? `урн: ${result.urnCount}` : 'не видно');
        $('info-last').textContent = item.time.toLocaleString('ru-RU', { hour: '2-digit', minute: '2-digit', second: '2-digit', day: 'numeric', month: 'short' });
        $('bar-text').textContent = paused ? 'Анализ на паузе' : `Прямая трансляция · ИИ ${result.elapsedMs} мс`;
    }

    function select(item) {
        selected = item;
        const view = statusView(item.result);
        $('watch').classList.toggle('alert', !!view.alert);
        $('watch-time').textContent = 'Обновлено: ' + item.time.toLocaleTimeString('ru-RU', { hour: '2-digit', minute: '2-digit' });
        $('watch-thumb').outerHTML = `<img id="watch-thumb" src="${item.url}" alt="Кадр камеры">`;
        $('watch-title').innerHTML = (view.alert ? TT.icon('alert') : '') + TT.esc(view.title);
        $('watch-fill').innerHTML = item.result.fillLevel != null ? `Заполненность: <b class="${view.alert ? 'text-red' : 'text-green'}">${item.result.fillLevel}%</b>` : '';
        $('watch-summary').textContent = item.result.summary;
        $('open-analysis').disabled = false;
        renderFrames();
    }

    function renderFrames() {
        if (!frames.length) return;
        $('frames').innerHTML = frames.map((f, i) => {
            const fill = f.result.fillLevel != null ? f.result.fillLevel + '%' : '—';
            const color = FULL.includes(f.result.status) ? 'text-red' : 'text-green';
            return `<button type="button" class="frame ${f === selected ? 'active' : ''}" data-i="${i}">` +
                `<img src="${f.url}" alt=""><span><time>${f.time.toLocaleTimeString('ru-RU', { hour: '2-digit', minute: '2-digit', second: '2-digit' })}</time>` +
                `<b class="${color}">${fill}</b></span></button>`;
        }).join('');
        $('frames').querySelectorAll('.frame').forEach(b => b.addEventListener('click', () => select(frames[Number(b.dataset.i)])));
    }

    // «Открыть анализ»: кадр крупно с рамками ИИ
    $('open-analysis').addEventListener('click', () => {
        if (!selected) return;
        const r = selected.result;
        const modal = TT.modal(`<canvas></canvas><p style="margin-top:14px"><b>${TT.esc(statusView(r).title)}</b> · ${TT.esc(r.summary)}</p>`);
        const img = new Image();
        img.onload = () => {
            const canvas = modal.querySelector('canvas');
            canvas.width = img.naturalWidth;
            canvas.height = img.naturalHeight;
            const ctx = canvas.getContext('2d');
            ctx.drawImage(img, 0, 0);
            TT.drawDetections(ctx, r.detections, img.naturalWidth / r.imageWidth, img.naturalHeight / r.imageHeight);
        };
        img.src = selected.url;
    });

    // «В моменте заполнился»: статус стабильно сменился с неполного на полный
    async function react(result, frame) {
        history.push(result.status);
        if (history.length > STABLE_FRAMES) history.shift();
        if (history.length < STABLE_FRAMES || history.some(s => s !== history[0])) return;

        const current = history[0];
        const previous = stableStatus;
        stableStatus = current;
        if (current === previous && !(FULL.includes(current) && Date.now() - lastReportAt > REMIND_MS)) return;

        if (current !== previous && previous) {
            log(`Статус: ${TT.STATUS[previous]?.text || previous} → ${TT.STATUS[current]?.text || current}`);
        }

        if (!FULL.includes(current) || FULL.includes(previous) && Date.now() - lastReportAt <= REMIND_MS) return;
        if (!place) {
            log('Бак заполнился, но место камеры неизвестно — отчёт не отправлен', 'error');
            return;
        }

        lastReportAt = Date.now();
        const form = new FormData();
        form.append('photo', frame, 'citycam.jpg');
        form.append('latitude', place.latitude);
        form.append('longitude', place.longitude);
        form.append('accuracy', place.accuracy);
        form.append('cityCamera', 'true');
        try {
            const data = await TT.api('/api/Report/camera', { method: 'POST', body: form });
            if (data.state) {
                log('Бак заполнился → отправлено в Тазалык: ' + data.message, 'ok');
                $('info-report').textContent = new Date().toLocaleTimeString('ru-RU', { hour: '2-digit', minute: '2-digit' });
                $('alert').hidden = false;
                setTimeout(() => $('alert').hidden = true, 5000);
                TT.toast('Мусоровоз вызван', 'ok');
            } else {
                log('Тазалык не принял кадр: ' + data.message, 'error');
            }
        } catch (e) {
            log('Не удалось отправить отчёт: ' + e.message, 'error');
        }
    }
})();
