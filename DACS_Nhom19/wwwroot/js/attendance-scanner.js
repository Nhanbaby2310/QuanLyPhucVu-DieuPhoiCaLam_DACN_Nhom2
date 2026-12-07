(function () {
    'use strict';

    function isLoopback(host) {
        return host === 'localhost' || host === '[::1]' || /^127\./.test(host);
    }

    function parseAttendanceUrl(value, currentOrigin, publicBase) {
        const current = new URL(currentOrigin);
        const phone = new URL(publicBase);
        let target;
        try { target = new URL(value.trim()); }
        catch { throw new Error('Mã này không chứa đường dẫn chấm công hợp lệ.'); }
        const tokens = target.searchParams.getAll('token');
        if (!['http:', 'https:'].includes(target.protocol) || target.username || target.password || target.hash ||
            target.pathname.toLowerCase() !== '/chamcong/quet' || tokens.length !== 1 ||
            !tokens[0] || tokens[0].length > 4096 || [...target.searchParams.keys()].some(key => key !== 'token')) {
            throw new Error('Đây không phải mã QR chấm công của nhà hàng.');
        }
        if (isLoopback(target.hostname) && !isLoopback(phone.hostname)) {
            target = new URL(target.pathname + target.search, phone.origin);
        } else if (target.origin !== current.origin && target.origin !== phone.origin) {
            throw new Error('Mã QR thuộc website khác. Hãy quét mã đang hiển thị tại quầy.');
        }
        return target.href;
    }

    if (typeof module === 'object' && module.exports) module.exports = { parseAttendanceUrl };
    if (typeof document === 'undefined') return;
    const root = document.getElementById('attendanceScanner');
    if (!root) return;

    const start = document.getElementById('startQrCamera');
    const stop = document.getElementById('stopQrCamera');
    const photo = document.getElementById('qrPhoto');
    const panel = document.getElementById('qrCameraPanel');
    const video = document.getElementById('qrCameraVideo');
    const canvas = document.getElementById('qrReaderCanvas');
    const context = canvas.getContext('2d', { willReadFrequently: true });
    const status = document.getElementById('qrScannerStatus');
    const canStream = window.isSecureContext && !!navigator.mediaDevices?.getUserMedia;
    let stream = null, frame = 0, version = 0, lastFrame = 0, navigating = false;

    function message(text, error = false) {
        status.textContent = text;
        status.className = error ? 'alert alert-warning' : 'alert alert-info';
    }

    function stopCamera() {
        version++;
        cancelAnimationFrame(frame);
        stream?.getTracks().forEach(track => track.stop());
        stream = null;
        video.pause();
        video.srcObject = null;
        panel.hidden = true;
        stop.hidden = true;
        start.disabled = !canStream;
    }

    function goToConfirmation(raw) {
        if (navigating) return;
        const destination = parseAttendanceUrl(raw, location.origin, root.dataset.publicBase);
        navigating = true;
        stopCamera();
        message('Đã đọc mã. Đang mở thông tin nhân viên và ca làm để bạn xác nhận…');
        location.assign(destination);
    }

    function decode(source, width, height, maximum) {
        const scale = Math.min(1, maximum / Math.max(width, height));
        canvas.width = Math.max(1, Math.round(width * scale));
        canvas.height = Math.max(1, Math.round(height * scale));
        context.drawImage(source, 0, 0, canvas.width, canvas.height);
        const pixels = context.getImageData(0, 0, canvas.width, canvas.height);
        return window.jsQR(pixels.data, pixels.width, pixels.height, { inversionAttempts: 'attemptBoth' });
    }

    function scanFrame(timestamp) {
        if (!stream || navigating) return;
        if (video.readyState >= 2 && timestamp - lastFrame >= 250) {
            lastFrame = timestamp;
            try {
                const result = decode(video, video.videoWidth, video.videoHeight, 1280);
                if (result) { goToConfirmation(result.data); return; }
            } catch (error) {
                stopCamera(); message(error.message || 'Không đọc được hình ảnh camera.', true); return;
            }
        }
        frame = requestAnimationFrame(scanFrame);
    }

    start.addEventListener('click', async () => {
        if (!canStream) return;
        start.disabled = true;
        const requestVersion = ++version;
        try {
            const camera = await navigator.mediaDevices.getUserMedia({ audio: false,
                video: { facingMode: { ideal: 'environment' }, width: { ideal: 1280 } } });
            if (requestVersion !== version || document.hidden) {
                camera.getTracks().forEach(track => track.stop()); return;
            }
            stream = camera;
            video.srcObject = stream;
            panel.hidden = false;
            stop.hidden = false;
            await video.play();
            message('Đưa mã QR Vào ca hoặc Ra ca tại quầy vào khung hình.');
            frame = requestAnimationFrame(scanFrame);
        } catch (error) {
            stopCamera();
            if (error.name === 'NotFoundError') {
                start.hidden = true;
                document.querySelector('label[for="qrPhoto"]').classList.replace('btn-outline-primary', 'btn-primary');
            }
            message(error.name === 'NotAllowedError'
                ? 'Chưa được phép dùng camera. Bạn có thể chọn “Chụp / chọn ảnh QR”.'
                : 'Không mở được camera trên thiết bị này. Hãy chụp/chọn ảnh QR hoặc dùng điện thoại.', true);
        }
    });
    stop.addEventListener('click', () => { stopCamera(); message('Đã dừng camera.'); });
    photo.addEventListener('change', async () => {
        const file = photo.files?.[0];
        if (!file) return;
        stopCamera();
        if (!file.type.startsWith('image/') || file.size > 10 * 1024 * 1024) {
            photo.value = ''; message('Chọn ảnh QR hợp lệ, dung lượng tối đa 10 MB.', true); return;
        }
        message('Đang đọc mã QR trong ảnh…');
        const objectUrl = URL.createObjectURL(file);
        try {
            const image = new Image();
            await new Promise((resolve, reject) => {
                image.onload = resolve; image.onerror = reject; image.src = objectUrl;
            });
            const result = decode(image, image.naturalWidth, image.naturalHeight, 2000);
            if (!result) throw new Error('Chưa đọc được mã. Hãy chụp rõ, lấy trọn mã QR còn hạn và tránh lóa màn hình.');
            goToConfirmation(result.data);
        } catch (error) {
            message(error.message || 'Không đọc được ảnh. Hãy chụp lại mã QR tại quầy.', true);
        } finally {
            URL.revokeObjectURL(objectUrl); photo.value = '';
        }
    });
    window.addEventListener('pagehide', stopCamera);
    document.addEventListener('visibilitychange', () => { if (document.hidden) stopCamera(); });
    if (!canStream) {
        start.disabled = true;
        start.hidden = true;
        document.querySelector('label[for="qrPhoto"]').classList.replace('btn-outline-primary', 'btn-primary');
        message('Trình duyệt hiện tại chưa cho quét camera trực tiếp. Chọn “Chụp / chọn ảnh QR” để tiếp tục ngay trên trang này.');
    }
})();
