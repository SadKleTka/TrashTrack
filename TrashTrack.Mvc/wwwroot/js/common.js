// Общие помощники для всех страниц. Глобальный объект TT.
const TT = (() => {
    const TOKEN_KEY = 'tt_jwt';
    const LOGIN_URL = '/AuthLogin/Home/Index';

    // Статусы заполненности: текст и цвет капли на карте
    const STATUS = {
        Overflow: { text: 'Переполнен', color: '#dc2626' },
        Full: { text: 'Полный', color: '#f97316' },
        Half: { text: 'Наполовину', color: '#eab308' },
        Empty: { text: 'Пустой', color: '#16a34a' },
        Unknown: { text: 'Неизвестно', color: '#6b7280' },
    };

    // Цвет рамки ИИ по смыслу класса
    const KIND_COLOR = { Bin: '#16a34a', Garbage: '#dc2626', Urn: '#2563eb', Unknown: '#6b7280' };

    const token = () => localStorage.getItem(TOKEN_KEY);

    function setToken(value) {
        localStorage.setItem(TOKEN_KEY, value);
    }

    function logout() {
        localStorage.removeItem(TOKEN_KEY);
        window.location.href = LOGIN_URL;
    }

    // Страница только для сотрудников Тазалыка: без токена — на вход, потом обратно сюда
    function requireAuth() {
        if (token()) return true;
        window.location.href = LOGIN_URL + '?return=' + encodeURIComponent(location.pathname);
        return false;
    }

    // fetch к нашему API; ответ всегда JSON. opts.json — тело запроса объектом
    async function api(url, opts = {}) {
        const { json, ...rest } = opts;
        const headers = { ...(rest.headers || {}) };
        if (token()) headers.Authorization = 'Bearer ' + token();
        if (json !== undefined) {
            headers['Content-Type'] = 'application/json';
            rest.body = JSON.stringify(json);
        }

        const res = await fetch(url, { ...rest, headers });
        if (res.status === 401 && token()) {
            // Токен протух (смена кончилась) — входим заново
            localStorage.removeItem(TOKEN_KEY);
            requireAuth();
            throw new Error('Нужно войти заново');
        }

        const text = await res.text();
        let data;
        try { data = text ? JSON.parse(text) : {}; } catch { data = { message: text }; }
        if (!res.ok) throw new Error(data.message || (res.status === 401 ? 'Нужно войти' : 'HTTP ' + res.status));
        return data;
    }

    function esc(s) {
        const d = document.createElement('div');
        d.textContent = s == null ? '' : String(s);
        return d.innerHTML;
    }

    // Ссылка на точку в 2ГИС (порядок: долгота, широта)
    function twoGisPointUrl(lon, lat) {
        return `https://2gis.kg/bishkek/geo/${lon},${lat}`;
    }

    // Геолокация одним вызовом: { latitude, longitude, accuracy }
    function locate(options = {}) {
        return new Promise((resolve, reject) => {
            if (!navigator.geolocation) {
                reject(new Error('Браузер не умеет определять местоположение'));
                return;
            }
            navigator.geolocation.getCurrentPosition(
                p => resolve({ latitude: p.coords.latitude, longitude: p.coords.longitude, accuracy: p.coords.accuracy }),
                e => reject(new Error(e.code === 1
                    ? 'Доступ к местоположению запрещён — разрешите его в настройках браузера'
                    : 'Не удалось определить местоположение: ' + e.message)),
                { enableHighAccuracy: true, timeout: 20000, maximumAge: 10000, ...options });
        });
    }

    function timeAgo(iso) {
        if (!iso) return '';
        const minutes = Math.round((Date.now() - new Date(iso).getTime()) / 60000);
        if (minutes < 1) return 'только что';
        if (minutes < 60) return `${minutes} мин назад`;
        const hours = Math.round(minutes / 60);
        if (hours < 24) return `${hours} ч назад`;
        return `${Math.round(hours / 24)} дн. назад`;
    }

    function toast(message, kind = 'info') {
        let box = document.getElementById('toasts');
        if (!box) {
            box = document.createElement('div');
            box.id = 'toasts';
            document.body.appendChild(box);
        }
        const t = document.createElement('div');
        t.className = 'toast toast-' + kind;
        t.textContent = message;
        box.appendChild(t);
        setTimeout(() => { t.classList.add('toast-hide'); setTimeout(() => t.remove(), 300); }, 4000);
    }

    // Рамки ИИ поверх картинки. Рамки приходят в пикселях фото на сервере (srcWidth × srcHeight)
    function drawDetections(ctx, detections, kx, ky) {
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

    return { STATUS, KIND_COLOR, token, setToken, logout, requireAuth, api, esc, twoGisPointUrl, locate, timeAgo, toast, drawDetections };
})();
