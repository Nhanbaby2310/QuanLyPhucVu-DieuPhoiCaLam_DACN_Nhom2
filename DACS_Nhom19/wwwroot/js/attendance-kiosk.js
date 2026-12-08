(() => {
    'use strict';
    const form = document.getElementById('qrForm');
    if (!form) return;
    const image = document.getElementById('qrImage');
    const status = document.getElementById('qrStatus');
    const header = document.getElementById('qrKindHeader');
    const mode = document.getElementById('loai');
    const button = document.getElementById('refreshQr');
    let token = '', expiresAt = 0, busy = false, nextRetry = 0;

    async function post(url, values) {
        const data = new FormData(form);
        for (const [key, value] of Object.entries(values)) data.set(key, value);
        const response = await fetch(url, { method: 'POST', body: data,
            credentials: 'same-origin', cache: 'no-store', signal: AbortSignal.timeout(12000) });
        if (!response.ok || response.redirected || !response.headers.get('content-type')?.includes('application/json'))
            throw new Error('Không cập nhật được QR. Kiểm tra kết nối hoặc đăng nhập lại.');
        return response.json();
    }

    async function refresh() {
        if (busy) return;
        busy = true;
        image.style.display = 'none';
        button.disabled = mode.disabled = true;
        header.textContent = 'QR ' + mode.value.toUpperCase() + ' CA';
        status.textContent = 'Đang tạo mã mới…';
        try {
            const result = await post(form.dataset.createUrl, { loai: mode.value, previousToken: token });
            if (!result.image || !result.token) throw new Error('Không nhận được mã mới.');
            token = result.token;
            expiresAt = performance.now() + result.lifetimeSeconds * 1000;
            image.src = result.image;
            image.alt = 'QR ' + mode.value.toLowerCase() + ' ca';
            image.style.display = 'inline-block';
            status.textContent = 'Mã dùng một lần — còn ' + result.lifetimeSeconds + ' giây.';
        } catch (error) {
            expiresAt = 0;
            nextRetry = performance.now() + 5000;
            status.textContent = error.message;
        } finally {
            busy = false;
            button.disabled = mode.disabled = false;
        }
    }

    async function check() {
        if (busy || document.hidden || performance.now() < nextRetry) return;
        if (!token || expiresAt <= performance.now()) return refresh();
        busy = true;
        try {
            const result = await post(form.dataset.stateUrl, { token });
            if (!result.usable) {
                image.style.display = 'none';
                expiresAt = 0;
            } else {
                image.style.display = 'inline-block';
                status.textContent = 'Mã dùng một lần — còn ' + Math.max(0, Math.ceil((expiresAt - performance.now()) / 1000)) + ' giây.';
            }
        } catch (error) {
            image.style.display = 'none';
            status.textContent = error.message;
            nextRetry = performance.now() + 5000;
        } finally { busy = false; }
        if (expiresAt === 0) await refresh();
    }

    mode.addEventListener('change', refresh);
    button.addEventListener('click', refresh);
    document.addEventListener('visibilitychange', () => {
        image.style.display = 'none';
        if (!document.hidden) check();
    });
    refresh();
    setInterval(check, 1000);
})();
