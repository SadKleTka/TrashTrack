// Страница ИИ-анализа: выбор фото → POST /api/Analysis → рамки поверх фото и итог
(() => {
    const fileInput = document.getElementById('photo');
    const dropzoneText = document.getElementById('dropzone-text');
    const preview = document.getElementById('preview');
    const canvas = document.getElementById('canvas');
    const analyzeBtn = document.getElementById('analyze-btn');
    const statusBtn = document.getElementById('status-btn');
    const modelStatus = document.getElementById('model-status');
    const summary = document.getElementById('summary');
    const detectionsEl = document.getElementById('detections');
    const output = document.getElementById('output');

    const STATUS_TEXT = {
        Unknown: 'Бак не найден',
        Empty: 'Пустой',
        Half: 'Наполовину',
        Full: 'Полный',
        Overflow: 'Переполнен',
    };
    const KIND_COLOR = { Bin: '#16a34a', Garbage: '#dc2626', Unknown: '#6b7280' };

    let image = null;

    fileInput.addEventListener('change', () => {
        const file = fileInput.files[0];
        if (!file) return;

        dropzoneText.textContent = file.name;
        summary.hidden = true;
        detectionsEl.innerHTML = '';
        output.textContent = 'Фото выбрано. Нажмите «POST /api/Analysis».';

        const img = new Image();
        img.onload = () => {
            image = img;
            preview.hidden = false;
            draw([]);
            analyzeBtn.disabled = false;
        };
        // Браузер сам поворачивает фото по EXIF так же, как сервер (AutoOrient)
        img.src = URL.createObjectURL(file);
    });

    analyzeBtn.addEventListener('click', async () => {
        const file = fileInput.files[0];
        if (!file) return;

        analyzeBtn.disabled = true;
        output.textContent = 'Нейросеть смотрит на фото…';

        const form = new FormData();
        form.append('photo', file);

        try {
            const data = await TT.api('/api/Analysis', { method: 'POST', body: form });
            output.textContent = JSON.stringify(data, null, 2);
            showResult(data.result);
        } catch (e) {
            output.textContent = 'Ошибка: ' + e.message;
        } finally {
            analyzeBtn.disabled = false;
        }
    });

    statusBtn.addEventListener('click', async () => {
        try {
            const data = await TT.api('/api/Analysis/status');
            output.textContent = JSON.stringify(data, null, 2);
            renderModelStatus(data);
        } catch (e) {
            output.textContent = 'Ошибка: ' + e.message;
        }
    });

    function showResult(result) {
        if (!result) return;

        summary.hidden = false;
        summary.className = 'summary summary-' + result.status.toLowerCase();
        summary.innerHTML =
            `<strong>${TT.esc(STATUS_TEXT[result.status] || result.status)}` +
            (result.fillLevel != null ? ` · ~${result.fillLevel}%` : '') + '</strong>' +
            `<span>${TT.esc(result.summary)}</span>` +
            `<small>Нейросеть: ${result.elapsedMs} мс</small>`;

        detectionsEl.innerHTML = result.detections.map(d =>
            `<div class="detection"><i style="background:${KIND_COLOR[d.kind] || KIND_COLOR.Unknown}"></i>` +
            `${TT.esc(d.label)} <b>${Math.round(d.confidence * 100)}%</b></div>`
        ).join('');

        draw(result.detections, result.imageWidth, result.imageHeight);
    }

    function draw(detections, srcWidth, srcHeight) {
        if (!image) return;

        const maxWidth = preview.clientWidth || 600;
        const scale = Math.min(1, maxWidth / image.naturalWidth);
        canvas.width = Math.round(image.naturalWidth * scale);
        canvas.height = Math.round(image.naturalHeight * scale);

        const ctx = canvas.getContext('2d');
        ctx.drawImage(image, 0, 0, canvas.width, canvas.height);

        if (!detections.length) return;

        // Рамки приходят в пикселях фото на сервере; приводим к размеру canvas
        const kx = canvas.width / (srcWidth || image.naturalWidth);
        const ky = canvas.height / (srcHeight || image.naturalHeight);

        ctx.lineWidth = 3;
        ctx.font = '600 14px system-ui, sans-serif';
        for (const d of detections) {
            const color = KIND_COLOR[d.kind] || KIND_COLOR.Unknown;
            const x = d.x * kx, y = d.y * ky, w = d.width * kx, h = d.height * ky;
            ctx.strokeStyle = color;
            ctx.strokeRect(x, y, w, h);

            const label = `${d.label} ${Math.round(d.confidence * 100)}%`;
            const textWidth = ctx.measureText(label).width + 8;
            const labelY = y > 20 ? y - 20 : y;
            ctx.fillStyle = color;
            ctx.fillRect(x, labelY, textWidth, 20);
            ctx.fillStyle = '#fff';
            ctx.fillText(label, x + 4, labelY + 15);
        }
    }

    function renderModelStatus(data) {
        const status = data.status;
        if (!status || !status.isReady) {
            modelStatus.className = 'status-line status-error';
            modelStatus.textContent = 'Модель не готова: ' + (data.message || 'неизвестная ошибка');
            return;
        }

        const notConfigured = status.classes.filter(c => !c.configured).map(c => c.name);
        modelStatus.className = 'status-line ' + (notConfigured.length ? 'status-warn' : 'status-ok');
        modelStatus.textContent = `Модель готова, классов: ${status.classes.length}` +
            (notConfigured.length ? `. Не описаны в Ai:Classes: ${notConfigured.join(', ')}` : '');
    }

    TT.api('/api/Analysis/status').then(renderModelStatus).catch(e => {
        modelStatus.className = 'status-line status-error';
        modelStatus.textContent = 'Не удалось проверить модель: ' + e.message;
    });
})();
