// Общие помощники для всех страниц. Глобальный объект TT.
const TT = (() => {
    // fetch к нашему API; ответ всегда JSON
    async function api(url, opts = {}) {
        const res = await fetch(url, opts);
        const text = await res.text();
        let data;
        try { data = text ? JSON.parse(text) : {}; } catch { data = { message: text }; }
        if (!res.ok) throw new Error(data.message || ('HTTP ' + res.status));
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

    return { api, esc, twoGisPointUrl };
})();
