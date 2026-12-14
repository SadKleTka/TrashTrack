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

    let timer = null;
    let busy = false;
    let place = null;
    let history = [];
    let stableStatus = null;
    let lastReportAt = 0;

    setInterval(() => {
        $('clock').textContent = new Date().toLocaleString('ru-RU');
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

    function setStatus(text) {
        $('cctv-status').textContent = text;
    }

    $('start').addEventListener('click', async () => {
        try {
            await TTCamera.start(video);
        } catch (e) {
            log(e.message, 'error');
            return;
        }

        $('start').hidden = true;
        $('stop').hidden = false;
        $('rec').classList.add('on');
        setStatus('Камера включена, ИИ смотрит…');
        log('Камера включена');

        // Камера стоит на месте: её координаты = координаты площадки
        $('geo-status').textContent = 'Определяем место камеры…';
        try {
            place = await TT.locate();
            $('geo-status').textContent = `Место камеры: ${place.latitude.toFixed(5)}, ${place.longitude.toFixed(5)} (±${Math.round(place.accuracy)} м)`;
            $('geo-status').className = 'status-line status-ok';
        } catch (e) {
            $('geo-status').textContent = e.message + '. Без места камера не сможет вызвать мусоровоз';
            $('geo-status').className = 'status-line status-error';
        }

        tick();
        timer = setInterval(tick, Number($('interval').value));
    });

    $('interval').addEventListener('change', () => {
        if (!timer) return;
        clearInterval(timer);
        timer = setInterval(tick, Number($('interval').value));
    });

    $('stop').addEventListener('click', () => {
        clearInterval(timer);
        timer = null;
        TTCamera.stop(video);
        $('start').hidden = false;
        $('stop').hidden = true;
        $('rec').classList.remove('on');
        setStatus('Камера выключена');
        overlay.getContext('2d').clearRect(0, 0, overlay.width, overlay.height);
        history = [];
        stableStatus = null;
        log('Камера выключена');
    });

    async function tick() {
        if (busy || !video.srcObject || !video.videoWidth) return;
        busy = true;
        try {
            const frame = await TTCamera.capture(video, 960, 0.8);
            const form = new FormData();
            form.append('photo', frame, 'frame.jpg');
            const data = await TT.api('/api/Analysis', { method: 'POST', body: form });
            const result = data.result;
            draw(result);
            await react(result, frame);
        } catch (e) {
            setStatus('Ошибка: ' + e.message);
        } finally {
            busy = false;
        }
    }

    function draw(result) {
        overlay.width = video.clientWidth;
        overlay.height = video.clientHeight;
        const ctx = overlay.getContext('2d');
        ctx.clearRect(0, 0, overlay.width, overlay.height);
        if (!result) return;

        // Видео вписано в блок с сохранением пропорций (object-fit: contain): считаем поля
        const scale = Math.min(overlay.width / result.imageWidth, overlay.height / result.imageHeight);
        const offsetX = (overlay.width - result.imageWidth * scale) / 2;
        const offsetY = (overlay.height - result.imageHeight * scale) / 2;
        ctx.save();
        ctx.translate(offsetX, offsetY);
        TT.drawDetections(ctx, result.detections, scale, scale);
        ctx.restore();

        const status = TT.STATUS[result.status] || TT.STATUS.Unknown;
        setStatus(result.status === 'Unknown'
            ? (result.urnCount > 0 ? 'Видна только урна — мусоровоз не нужен' : 'Контейнер в кадре не найден')
            : `${status.text}` + (result.fillLevel != null ? ` · ~${result.fillLevel}%` : '') + ` · ИИ ${result.elapsedMs} мс`);
    }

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
                $('alert').hidden = false;
                setTimeout(() => $('alert').hidden = true, 5000);
            } else {
                log('Тазалык не принял кадр: ' + data.message, 'error');
            }
        } catch (e) {
            log('Не удалось отправить отчёт: ' + e.message, 'error');
        }
    }
})();
