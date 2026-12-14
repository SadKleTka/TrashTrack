// Камера телефона в браузере. Глобальный объект TTCamera.
// Браузер даёт камеру только на https или localhost — для телефона нужен https (см. README).
const TTCamera = (() => {
    async function start(video) {
        if (!navigator.mediaDevices || !navigator.mediaDevices.getUserMedia) {
            throw new Error(window.isSecureContext
                ? 'Браузер не даёт доступ к камере'
                : 'Камера работает только по https или на localhost. Откройте сайт по https-ссылке');
        }

        let stream;
        try {
            stream = await navigator.mediaDevices.getUserMedia({
                video: { facingMode: { ideal: 'environment' }, width: { ideal: 1280 }, height: { ideal: 720 } },
                audio: false,
            });
        } catch (e) {
            throw new Error(e.name === 'NotAllowedError'
                ? 'Доступ к камере запрещён — разрешите его в настройках браузера'
                : 'Не удалось включить камеру: ' + e.message);
        }

        video.setAttribute('playsinline', '');
        video.muted = true;
        video.srcObject = stream;
        await video.play();
        return stream;
    }

    function stop(video) {
        if (video.srcObject) video.srcObject.getTracks().forEach(t => t.stop());
        video.srcObject = null;
    }

    // Текущий кадр в jpeg; длинная сторона не больше maxSide
    function capture(video, maxSide = 1280, quality = 0.88) {
        const scale = Math.min(1, maxSide / Math.max(video.videoWidth, video.videoHeight));
        const canvas = document.createElement('canvas');
        canvas.width = Math.round(video.videoWidth * scale);
        canvas.height = Math.round(video.videoHeight * scale);
        canvas.getContext('2d').drawImage(video, 0, 0, canvas.width, canvas.height);
        return new Promise((resolve, reject) =>
            canvas.toBlob(b => b ? resolve(b) : reject(new Error('Не удалось снять кадр')), 'image/jpeg', quality));
    }

    return { start, stop, capture };
})();
