// Общие помощники для всех страниц. Глобальный объект TT.
const TT = (() => {
    const TOKEN_KEY = 'tt_jwt';
    const ME_KEY = 'tt_me';
    const LOGIN_URL = '/AuthLogin/Home/Index';

    // Статусы заполненности: текст, цвет на карте и стиль плашки
    const STATUS = {
        Overflow: { text: 'Переполнен', color: '#dc2626', chip: 'chip-red', bar: 'red' },
        Full: { text: 'Полный', color: '#e0a106', chip: 'chip-amber', bar: 'amber' },
        Half: { text: 'Наполовину', color: '#16a34a', chip: '', bar: '' },
        Empty: { text: 'Пустой', color: '#16a34a', chip: '', bar: '' },
        Unknown: { text: 'Неизвестно', color: '#6b7280', chip: 'chip-gray', bar: '' },
    };

    // Цвет рамки ИИ по смыслу класса
    const KIND_COLOR = { Bin: '#16a34a', Garbage: '#dc2626', Urn: '#2563eb', Unknown: '#6b7280' };
    const ROLE_TEXT = { Driver: 'Водитель мусоровоза', Dispatcher: 'Диспетчер Тазалыка', Admin: 'Администратор' };

    const token = () => localStorage.getItem(TOKEN_KEY);

    function setToken(value) {
        localStorage.setItem(TOKEN_KEY, value);
        sessionStorage.removeItem(ME_KEY);
    }

    function logout() {
        localStorage.removeItem(TOKEN_KEY);
        sessionStorage.removeItem(ME_KEY);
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
            sessionStorage.removeItem(ME_KEY);
            requireAuth();
            throw new Error('Нужно войти заново');
        }

        const text = await res.text();
        let data;
        try { data = text ? JSON.parse(text) : {}; } catch { data = { message: text }; }
        if (!res.ok) throw new Error(data.message || (res.status === 401 ? 'Нужно войти' : 'HTTP ' + res.status));
        return data;
    }

    // Кто вошёл (запоминаем на вкладку, чтобы шапка не дёргала API на каждой странице)
    async function me() {
        if (!token()) return null;
        const cached = sessionStorage.getItem(ME_KEY);
        if (cached) return JSON.parse(cached);
        try {
            const data = await api('/api/Auth/me');
            sessionStorage.setItem(ME_KEY, JSON.stringify(data.user));
            return data.user;
        } catch {
            return null;
        }
    }

    function esc(s) {
        const d = document.createElement('div');
        d.textContent = s == null ? '' : String(s);
        return d.innerHTML;
    }

    // Иконка из набора /images/icons.svg
    function icon(name, cls = '') {
        return `<svg class="ic ${cls}"><use href="/images/icons.svg#i-${name}"/></svg>`;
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

    function formatDateTime(iso) {
        if (!iso) return '—';
        return new Date(iso).toLocaleString('ru-RU', { day: 'numeric', month: 'short', hour: '2-digit', minute: '2-digit' });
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

    // Рамки ИИ поверх картинки. Рамки приходят в пикселях фото на сервере; kx, ky — во сколько раз картинка меньше
    function drawDetections(ctx, detections, kx, ky) {
        ctx.lineWidth = 3;
        ctx.font = '700 14px Manrope, system-ui, sans-serif';
        for (const d of detections) {
            const color = KIND_COLOR[d.kind] || KIND_COLOR.Unknown;
            const x = d.x * kx, y = d.y * ky, w = d.width * kx, h = d.height * ky;
            ctx.strokeStyle = color;
            ctx.strokeRect(x, y, w, h);

            const label = `${d.label} ${Math.round(d.confidence * 100)}%`;
            const textWidth = ctx.measureText(label).width + 10;
            const labelY = y > 22 ? y - 22 : y;
            ctx.fillStyle = color;
            ctx.fillRect(x, labelY, textWidth, 22);
            ctx.fillStyle = '#fff';
            ctx.fillText(label, x + 5, labelY + 16);
        }
    }

    // Модальное окно: возвращает элемент содержимого; закрывается по фону, крестику и Esc
    function modal(html) {
        const backdrop = document.createElement('div');
        backdrop.className = 'modal-backdrop';
        backdrop.innerHTML = `<div class="modal"><div class="card-head"><span></span>` +
            `<button class="icon-btn" type="button" data-close aria-label="Закрыть">${icon('x')}</button></div>${html}</div>`;
        const close = () => { backdrop.remove(); document.removeEventListener('keydown', onKey); };
        const onKey = e => { if (e.key === 'Escape') close(); };
        backdrop.addEventListener('click', e => { if (e.target === backdrop || e.target.closest('[data-close]')) close(); });
        document.addEventListener('keydown', onKey);
        document.body.appendChild(backdrop);
        return backdrop.querySelector('.modal');
    }

    // Кнопка-глазик у пароля
    function initPasswordToggles() {
        document.querySelectorAll('[data-toggle-password]').forEach(button => {
            button.addEventListener('click', () => {
                const input = button.parentElement.querySelector('input');
                const show = input.type === 'password';
                input.type = show ? 'text' : 'password';
                button.innerHTML = icon(show ? 'eye' : 'eye-off');
                button.setAttribute('aria-label', show ? 'Скрыть пароль' : 'Показать пароль');
            });
        });
    }

    // Шапка: справа «Войти» или колокольчик и профиль; мобильное меню
    async function initHeader() {
        const actions = document.getElementById('header-actions');
        const drawer = document.getElementById('drawer');
        const backdrop = document.getElementById('drawer-backdrop');
        const drawerAuth = document.getElementById('drawer-auth');
        if (!actions) return;

        const toggleDrawer = open => {
            drawer.hidden = !open;
            backdrop.hidden = !open;
            document.body.style.overflow = open ? 'hidden' : '';
        };
        document.getElementById('burger').addEventListener('click', () => toggleDrawer(true));
        document.getElementById('drawer-close').addEventListener('click', () => toggleDrawer(false));
        backdrop.addEventListener('click', () => toggleDrawer(false));

        const user = await me();
        if (!user) {
            actions.innerHTML = `<a class="btn btn-outline btn-sm" href="${LOGIN_URL}">${icon('user')}Войти</a>`;
            drawerAuth.innerHTML = `<a href="${LOGIN_URL}">${icon('user')}Вход для сотрудников</a>` +
                `<a href="/AuthRegister/Home/Index">${icon('user-plus')}Регистрация</a>`;
            return;
        }

        const name = user.fullName || user.username;
        const initials = name.split(/\s+/).map(w => w[0]).join('').slice(0, 2).toUpperCase();
        actions.innerHTML =
            `<a class="icon-btn" href="/Map/Home/Index" aria-label="Карта Тазалыка" id="header-bell">${icon('bell')}<span class="dot" hidden></span></a>` +
            `<div class="user-wrap" id="user-wrap"><button class="user-chip" type="button" id="user-chip" aria-haspopup="menu">` +
            `<span class="avatar">${esc(initials)}</span><span><b>${esc(name)}</b><small>${esc(ROLE_TEXT[user.role] || user.role)}</small></span></button>` +
            `<div class="user-menu" id="user-menu" role="menu" hidden>` +
            `<a href="/Map/Home/Index">${icon('map')}Карта Тазалыка</a>` +
            `<button type="button" data-logout>${icon('logout')}Выйти</button></div></div>`;

        const wrap = document.getElementById('user-wrap');
        const menu = document.getElementById('user-menu');
        document.getElementById('user-chip').addEventListener('click', () => { menu.hidden = !menu.hidden; });
        menu.querySelector('[data-logout]').addEventListener('click', logout);
        document.addEventListener('click', e => { if (!wrap.contains(e.target)) menu.hidden = true; });

        drawerAuth.innerHTML = `<div class="drawer-user">${esc(name)} · ${esc(ROLE_TEXT[user.role] || user.role)}</div>` +
            `<a href="#" data-logout>${icon('logout')}Выйти</a>`;
        drawerAuth.querySelector('[data-logout]').addEventListener('click', e => { e.preventDefault(); logout(); });
    }

    // Точка на колокольчике: есть полные баки (ставит карта)
    function setBellDot(on) {
        const dot = document.querySelector('#header-bell .dot');
        if (dot) dot.hidden = !on;
    }

    document.addEventListener('DOMContentLoaded', () => {
        initHeader();
        initPasswordToggles();
    });

    return {
        STATUS, KIND_COLOR, ROLE_TEXT, token, setToken, logout, requireAuth, api, me, esc, icon, twoGisPointUrl,
        locate, timeAgo, formatDateTime, toast, drawDetections, modal, setBellDot,
    };
})();
