// Страница ИИ-анализа: выбор фото → POST /api/Analysis → рамки поверх фото, заполненность, проблемы, рекомендация
(() => {
    const $ = id => document.getElementById(id);
    const canvas = $('canvas');
    const box = $('photo-box');

    const WASTE_TEXT = {
        Bulky: 'Крупногабаритный мусор — нужен самосвал с погрузчиком',
        Construction: 'Строительный мусор',
        Green: 'Ветки и листья',
    };

    let file = null;
    let image = null;
    let lastResult = null;

    function choose(f) {
        if (!f) return;
        if (!f.type.startsWith('image/')) {
            TT.toast('Это не картинка', 'error');
            return;
        }
        file = f;
        lastResult = null;
        const img = new Image();
        img.onload = () => {
            image = img;
            box.classList.add('filled');
            box.querySelector('.empty').hidden = true;
            canvas.hidden = false;
            $('zoom').hidden = false;
            $('loaded-chip').hidden = false;
            $('analyze').disabled = false;
            draw(canvas, null);
        };
        // Браузер сам поворачивает фото по EXIF так же, как сервер
        img.src = URL.createObjectURL(f);
    }

    $('camera-input').addEventListener('change', e => choose(e.target.files[0]));
    $('gallery-input').addEventListener('change', e => choose(e.target.files[0]));
    ['dragenter', 'dragover'].forEach(n => box.addEventListener(n, e => { e.preventDefault(); box.style.borderColor = 'var(--green-600)'; }));
    ['dragleave', 'drop'].forEach(n => box.addEventListener(n, e => { e.preventDefault(); box.style.borderColor = ''; }));
    box.addEventListener('drop', e => choose(e.dataTransfer.files[0]));

    // Фото и рамки ИИ на canvas нужной ширины
    function draw(target, result, maxWidth) {
        if (!image) return;
        const width = maxWidth || target.parentElement.clientWidth || 600;
        const scale = Math.min(1, width / image.naturalWidth) * (window.devicePixelRatio > 1 ? 2 : 1);
        target.width = Math.round(image.naturalWidth * scale);
        target.height = Math.round(image.naturalHeight * scale);
        const ctx = target.getContext('2d');
        ctx.drawImage(image, 0, 0, target.width, target.height);
        if (result && result.detections.length) {
            TT.drawDetections(ctx, result.detections,
                target.width / (result.imageWidth || image.naturalWidth),
                target.height / (result.imageHeight || image.naturalHeight));
        }
    }

    $('zoom').addEventListener('click', () => {
        const modal = TT.modal('<canvas></canvas>');
        draw(modal.querySelector('canvas'), lastResult, 1400);
    });

    $('analyze').addEventListener('click', async () => {
        if (!file) return;
        const button = $('analyze');
        button.disabled = true;
        button.innerHTML = TT.icon('sparkles') + 'Нейросеть смотрит на фото…';

        const form = new FormData();
        form.append('photo', file);
        try {
            const data = await TT.api('/api/Analysis', { method: 'POST', body: form });
            $('output').textContent = JSON.stringify(data, null, 2);
            lastResult = data.result;
            show(data.result);
        } catch (e) {
            TT.toast('Ошибка: ' + e.message, 'error');
        } finally {
            button.disabled = false;
            button.innerHTML = TT.icon('sparkles') + 'Анализировать';
        }
    });

    function show(result) {
        if (!result) return;
        draw(canvas, result);
        $('result-empty').hidden = true;
        $('result').hidden = false;
        $('elapsed').textContent = `ИИ: ${result.elapsedMs} мс`;
        $('stat-time').textContent = result.elapsedMs < 1000 ? `${result.elapsedMs} мс` : `${(result.elapsedMs / 1000).toFixed(1)} с`;

        const status = TT.STATUS[result.status] || TT.STATUS.Unknown;
        const urgent = result.status === 'Overflow';
        const full = result.status === 'Full';
        const nothing = result.status === 'Unknown' && !result.hasGarbageNearby;

        const title = {
            Overflow: result.fillLevel != null ? 'Контейнер переполнен' : 'Мусор вне контейнера',
            Full: 'Контейнер полный',
            Half: 'Заполнен наполовину',
            Empty: 'Контейнер почти пустой',
            Unknown: result.urnCount > 0 ? 'Это урна, а не контейнер' : 'Контейнер не найден',
        }[result.status];
        const sub = urgent ? 'Заполненность превышает допустимый уровень.'
            : full ? 'Пора вывозить.'
            : nothing ? 'На фото не видно контейнера для мусоровоза.'
            : 'Вывоз пока не нужен.';

        const banner = $('banner');
        banner.className = 'result-banner ' + (urgent ? 'bad' : full ? 'warn' : '');
        banner.innerHTML = `<span class="badge-icon lg ${urgent ? 'red' : full ? 'amber' : ''}">${TT.icon(urgent || full ? 'alert' : nothing ? 'info' : 'check-circle')}</span>` +
            `<div><h3>${TT.esc(title)}</h3><p>${TT.esc(sub)}</p></div>`;

        $('fill-block').hidden = result.fillLevel == null;
        if (result.fillLevel != null) {
            $('fill-value').textContent = result.fillLevel + '%';
            $('fill-value').style.color = urgent ? 'var(--red)' : full ? 'var(--amber-700)' : 'var(--green-950)';
            $('fill-bar').className = 'progress ' + status.bar;
            $('fill-bar').firstElementChild.style.width = Math.min(100, result.fillLevel) + '%';
        }

        const problems = [];
        if (result.fillLevel != null && result.fillLevel >= 90) problems.push(['trash', 'Критическая заполненность (≥ 90%)', '']);
        else if (full) problems.push(['trash', `Контейнер заполнен на ~${result.fillLevel}%`, 'warn']);
        if (result.hasGarbageNearby) problems.push(['box', 'Мусор вне контейнера', '']);
        for (const type of result.wasteTypes || []) {
            if (WASTE_TEXT[type]) problems.push(['alert', WASTE_TEXT[type], 'warn']);
        }
        if (result.urnCount > 0) problems.push(['info', `Урн на фото: ${result.urnCount} — их выносят вручную`, 'ok']);
        if (result.binCount > 1) problems.push(['layers', `Контейнеров на фото: ${result.binCount}`, 'ok']);
        if (!problems.some(p => p[2] !== 'ok')) problems.unshift(['check-circle', nothing ? 'Проблем не найдено: на фото нет контейнера' : 'Проблем не найдено', 'ok']);
        $('problems').innerHTML = problems.map(([ic, text, kind]) => `<li class="${kind}">${TT.icon(ic)}${TT.esc(text)}</li>`).join('');

        const needsTruck = urgent || full;
        $('reco').innerHTML = `<span class="badge-icon">${TT.icon('truck')}</span><div><b>Рекомендация</b><span>${
            urgent ? 'Требуется внеплановый вывоз в ближайшее время.'
            : full ? 'Добавить площадку в ближайший рейс мусоровоза.'
            : nothing ? 'Сфотографируйте контейнерную площадку целиком.'
            : 'Вывоз не требуется — проверьте позже.'}</span></div>`;
        $('report-link').hidden = !needsTruck;

        $('detections').innerHTML = result.detections.length
            ? result.detections.map(d => `<span class="det-chip"><i style="background:${TT.KIND_COLOR[d.kind] || TT.KIND_COLOR.Unknown}"></i>` +
                `${TT.esc(d.label)} <b>${Math.round(d.confidence * 100)}%</b></span>`).join('')
            : '<span class="muted">Ничего</span>';
    }

    window.addEventListener('resize', () => { if (image) draw(canvas, lastResult); });

    TT.api('/api/Analysis/status').then(data => {
        const status = data.status;
        if (!status || !status.isReady) {
            $('model-error').hidden = false;
            $('model-error').innerHTML = TT.icon('alert') + `<span>Модель не готова: ${TT.esc(data.message || 'неизвестная ошибка')}</span>`;
            return;
        }
        $('stat-classes').textContent = status.classes.length;
    }).catch(e => {
        $('model-error').hidden = false;
        $('model-error').innerHTML = TT.icon('alert') + `<span>Не удалось проверить модель: ${TT.esc(e.message)}</span>`;
    });
})();
