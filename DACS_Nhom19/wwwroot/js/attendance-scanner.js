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
    const panel = document.getElementById('qrCameraPanel');
    const video = document.getElementById('qrCameraVideo');
    const canvas = document.getElementById('qrReaderCanvas');
    const context = canvas.getContext('2d', { willReadFrequently: true });
    const status = document.getElementById('qrScannerStatus');
    const selection = document.getElementById('qrShiftSelection');
    const choices = document.getElementById('qrShiftChoices');
    const receipt = document.getElementById('qrAttendanceReceipt');
    const canStream = window.isSecureContext && !!navigator.mediaDevices?.getUserMedia;
    let stream = null, frame = 0, version = 0, lastFrame = 0, submitting = false;
    let pendingToken = null, lastRejected = '', rejectedAt = 0;

    function message(text, kind = 'info') {
        status.textContent = text;
        status.className = 'alert alert-' + kind;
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
        start.disabled = !canStream || submitting;
    }

    function setChoiceBusy(busy) {
        choices.querySelectorAll('button').forEach(button => { button.disabled = busy; });
    }

    function showReceipt(data) {
        receipt.hidden = false;
        document.getElementById('qrReceiptEmployee').textContent =
            [data.hoTen, data.maNhanVienCode].filter(Boolean).join(' — ');
        document.getElementById('qrReceiptShift').textContent =
            [data.loai ? data.loai + ' ca' : '', data.tenCa, data.ngayLam,
                data.batDau && data.ketThuc ? data.batDau + ' – ' + data.ketThuc : ''].filter(Boolean).join(' · ');
        document.getElementById('qrReceiptMessage').textContent = data.message;
        document.getElementById('qrReceiptHeading').focus();
    }

    function showChoices(data, token) {
        const assignments = data.assignments;
        if (!Array.isArray(assignments) || !assignments.length ||
            assignments.some(item => !Number.isInteger(item.maPhanCong) || item.maPhanCong <= 0)) {
            throw new Error('Không nhận được danh sách ca hợp lệ. Hãy tải lại trang và kiểm tra lịch làm.');
        }
        pendingToken = token;
        choices.replaceChildren();
        document.getElementById('qrShiftSelectionInfo').textContent =
            [data.hoTen, data.maNhanVienCode, data.loai ? 'Quét ' + data.loai.toLowerCase() + ' ca' : '']
                .filter(Boolean).join(' — ');
        assignments.forEach(item => {
            const button = document.createElement('button');
            button.type = 'button';
            button.className = 'btn btn-outline-primary text-start';
            button.textContent = [item.tenCa, item.ngayLam,
                item.batDau && item.ketThuc ? item.batDau + ' – ' + item.ketThuc : ''].filter(Boolean).join(' · ');
            button.addEventListener('click', () => {
                if (!submitting && pendingToken) void submitToken(pendingToken, item.maPhanCong);
            });
            choices.append(button);
        });
        selection.hidden = false;
        message(data.message || 'Có nhiều ca phù hợp. Chọn đúng ca để ghi nhận chấm công.');
        choices.querySelector('button')?.focus();
    }

    async function submitToken(token, maPhanCong) {
        if (submitting) return;
        submitting = true;
        stopCamera();
        setChoiceBusy(true);
        message('Đã nhận mã. Đang kiểm tra ca và lưu chấm công…');
        const abort = new AbortController();
        const timeout = setTimeout(() => abort.abort(), 20000);
        let receivedResponse = false;
        try {
            const body = new URLSearchParams({ token,
                __RequestVerificationToken: root.querySelector('input[name="__RequestVerificationToken"]').value });
            if (maPhanCong) body.set('maPhanCong', String(maPhanCong));
            const response = await fetch(root.dataset.submitUrl, { method: 'POST', body,
                credentials: 'same-origin', headers: { Accept: 'application/json' }, signal: abort.signal });
            if (response.redirected || response.status === 401 || response.status === 403) {
                receivedResponse = true;
                throw new Error('Phiên đăng nhập hoặc quyền chấm công không còn hợp lệ. Hãy đăng nhập lại rồi kiểm tra lịch sử chấm công.');
            }
            let data;
            try { data = await response.json(); }
            catch { throw new Error('Máy chủ chưa trả về kết quả chấm công rõ ràng. Hãy kiểm tra lịch sử trước khi quét lại.'); }
            receivedResponse = true;
            if (!response.ok || !data || (data.success !== true && data.requiresSelection !== true)) {
                const errorText = !response.ok && data?.success === true
                    ? 'Máy chủ chưa xác nhận kết quả chấm công rõ ràng. Hãy kiểm tra lịch sử trước khi quét lại.'
                    : data?.message || 'Không ghi nhận được chấm công. Hãy kiểm tra ca làm và quét mã mới tại quầy.';
                throw new Error(errorText);
            }
            if (data.success === true) {
                selection.hidden = true;
                choices.replaceChildren();
                pendingToken = null;
                showReceipt(data);
                message('Máy chủ đã lưu chấm công thành công. Mã QR vừa dùng đã hết hiệu lực.', 'success');
                start.textContent = 'Quét tiếp';
            } else if (data.requiresSelection === true) {
                showChoices(data, token);
                start.textContent = 'Quét mã khác';
            }
        } catch (error) {
            selection.hidden = true;
            pendingToken = null;
            message(receivedResponse ? error.message :
                'Chưa nhận được xác nhận từ máy chủ. Có thể mạng bị gián đoạn; hãy kiểm tra lịch sử chấm công trước khi quét lại.', 'warning');
            start.textContent = 'Quét mã mới';
        } finally {
            clearTimeout(timeout);
            submitting = false;
            start.disabled = !canStream;
            setChoiceBusy(false);
        }
    }

    function decode() {
        const width = video.videoWidth, height = video.videoHeight;
        const scale = Math.min(1, 1600 / Math.max(width, height));
        canvas.width = Math.max(1, Math.round(width * scale));
        canvas.height = Math.max(1, Math.round(height * scale));
        context.drawImage(video, 0, 0, canvas.width, canvas.height);
        const pixels = context.getImageData(0, 0, canvas.width, canvas.height);
        return window.jsQR(pixels.data, pixels.width, pixels.height, { inversionAttempts: 'attemptBoth' });
    }

    function scanFrame(timestamp) {
        if (!stream || submitting) return;
        if (video.readyState >= 2 && timestamp - lastFrame >= 250) {
            lastFrame = timestamp;
            try {
                const result = decode();
                if (result && (result.data !== lastRejected || timestamp - rejectedAt > 2000)) {
                    try {
                        const url = parseAttendanceUrl(result.data, location.origin, root.dataset.publicBase);
                        void submitToken(new URL(url).searchParams.get('token'));
                        return;
                    } catch (error) {
                        lastRejected = result.data;
                        rejectedAt = timestamp;
                        message(error.message, 'warning');
                    }
                }
            } catch {
                stopCamera();
                message('Không đọc được luồng camera. Hãy bật lại camera hoặc mở trang bằng trình duyệt trên điện thoại.', 'warning');
                return;
            }
        }
        frame = requestAnimationFrame(scanFrame);
    }

    start.addEventListener('click', async () => {
        if (!canStream || submitting) return;
        stopCamera();
        start.disabled = true;
        selection.hidden = true;
        receipt.hidden = true;
        choices.replaceChildren();
        pendingToken = null;
        lastRejected = '';
        const requestVersion = ++version;
        message('Đang mở camera. Hãy cho phép trình duyệt truy cập camera khi được hỏi.');
        try {
            if (!context || typeof window.jsQR !== 'function') {
                throw new Error('Không tải được bộ đọc QR. Hãy tải lại trang khi có kết nối mạng.');
            }
            const camera = await navigator.mediaDevices.getUserMedia({ audio: false,
                video: { facingMode: { ideal: 'environment' }, width: { ideal: 1920 }, height: { ideal: 1080 } } });
            if (requestVersion !== version || document.hidden) {
                camera.getTracks().forEach(track => track.stop());
                return;
            }
            stream = camera;
            video.srcObject = stream;
            panel.hidden = false;
            stop.hidden = false;
            await video.play();
            if (requestVersion !== version || !stream) return;
            lastFrame = 0;
            message('Đưa mã QR Vào ca hoặc Ra ca đang hiển thị tại quầy vào khung hình.');
            frame = requestAnimationFrame(scanFrame);
        } catch (error) {
            if (requestVersion !== version) return;
            stopCamera();
            if (error.name === 'NotAllowedError' || error.name === 'PermissionDeniedError') {
                message('Chưa được cấp quyền camera. Hãy cho phép Camera trong cài đặt website của trình duyệt rồi bấm bật camera lại. Nếu mở từ Zalo, hãy mở trang bằng Safari hoặc Chrome.', 'warning');
            } else if (error.name === 'NotFoundError' || error.name === 'DevicesNotFoundError') {
                message('Thiết bị không có camera khả dụng. Nếu máy tính không có webcam, hãy đăng nhập và mở mục Quét QR chấm công trên điện thoại.', 'warning');
            } else if (error.name === 'NotReadableError' || error.name === 'TrackStartError') {
                message('Camera đang bận hoặc không mở được. Hãy đóng ứng dụng khác đang dùng camera rồi thử lại.', 'warning');
            } else {
                message(error.message || 'Không mở được camera. Hãy kiểm tra quyền Camera hoặc dùng Safari/Chrome trên điện thoại.', 'warning');
            }
        }
    });
    stop.addEventListener('click', () => { stopCamera(); message('Đã dừng camera. Bấm bật camera để quét lại.'); });
    window.addEventListener('pagehide', stopCamera);
    document.addEventListener('visibilitychange', () => {
        if (document.hidden) {
            const wasOpen = !!stream;
            stopCamera();
            if (wasOpen && !submitting) message('Camera đã dừng khi bạn rời trang. Bấm bật camera để tiếp tục.');
        }
    });
    if (!window.isSecureContext) {
        start.disabled = true;
        message('Camera trực tiếp cần địa chỉ HTTPS có chứng chỉ được điện thoại tin cậy. Địa chỉ HTTP trong mạng nội bộ không mở được camera trên điện thoại. Hãy dùng đường dẫn HTTPS của nhóm rồi mở lại mục Quét QR chấm công.', 'warning');
    } else if (!canStream) {
        start.disabled = true;
        message('Trình duyệt này chưa hỗ trợ mở camera. Hãy mở trang HTTPS bằng Safari hoặc Chrome trên điện thoại; máy tính cần trình duyệt có hỗ trợ camera và webcam.', 'warning');
    }
})();
