// Run from the repository root: node tests/AttendanceScannerChecks/scanner-checks.cjs
// Uses browser API doubles. Actual camera/decoder/phone integration is tested separately.
const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const vm = require('node:vm');
const sourcePath = path.resolve(__dirname, '../../DACS_Nhom19/wwwroot/js/attendance-scanner.js');
const source = fs.readFileSync(sourcePath, 'utf8');
const { parseAttendanceUrl: parse } = require(sourcePath);
const origin = 'https://restaurant.test';
const tokenUrl = origin + '/ChamCong/Quet?token=one-use-token';
let checks = 0;

class Element {
    constructor() { this.hidden = false; this.disabled = false; this.textContent = ''; this.className = ''; this.handlers = {}; this.children = []; this.dataset = {}; }
    addEventListener(name, handler) { this.handlers[name] = handler; }
    append(item) { this.children.push(item); }
    replaceChildren() { this.children = []; }
    querySelectorAll() { return this.children; }
    querySelector() { return this.children[0]; }
    focus() { this.focused = true; }
    async click() { if (!this.disabled) await this.handlers.click?.(); }
}
async function settle() { for (let i = 0; i < 5; i++) await new Promise(resolve => setImmediate(resolve)); }
function fixture(options = {}) {
    const ids = ['attendanceScanner', 'startQrCamera', 'stopQrCamera', 'qrCameraPanel', 'qrCameraVideo', 'qrReaderCanvas',
        'qrScannerStatus', 'qrShiftSelection', 'qrShiftChoices', 'qrAttendanceReceipt', 'qrReceiptHeading',
        'qrReceiptEmployee', 'qrReceiptShift', 'qrReceiptMessage', 'qrShiftSelectionInfo'];
    const elements = Object.fromEntries(ids.map(id => [id, new Element()]));
    ['stopQrCamera', 'qrCameraPanel', 'qrShiftSelection', 'qrAttendanceReceipt'].forEach(id => { elements[id].hidden = true; });
    const get = id => elements[id];
    get('attendanceScanner').dataset = { publicBase: origin, submitUrl: '/ChamCong/QuetTrucTiep' };
    get('attendanceScanner').querySelector = () => ({ value: 'csrf-value' });
    const video = get('qrCameraVideo');
    Object.assign(video, { readyState: 2, videoWidth: 1920, videoHeight: 1080, play: async () => {}, pause() {} });
    get('qrReaderCanvas').getContext = () => ({ drawImage() {}, getImageData: () => ({ data: new Uint8Array(4), width: 1, height: 1 }) });
    const track = { stopped: false, stop() { this.stopped = true; } };
    const media = { getTracks: () => [track] };
    const document = { hidden: false, handlers: {}, getElementById: get, createElement: () => new Element(),
        addEventListener(name, handler) { this.handlers[name] = handler; } };
    const posts = [], frames = new Map();
    let nextFrame = 0, decodedUrl = options.decodedUrl || tokenUrl;
    const window = { isSecureContext: options.secure !== false, handlers: {}, jsQR: () => ({ data: decodedUrl }),
        addEventListener(name, handler) { this.handlers[name] = handler; } };
    const navigator = { mediaDevices: options.unsupported ? undefined : { getUserMedia: async () => {
        if (options.cameraError) throw new DOMException('camera error', options.cameraError);
        return options.cameraPromise || media;
    } } };
    vm.runInNewContext(source, { window, document, navigator, location: { origin }, URL, URLSearchParams, AbortController,
        setTimeout, clearTimeout, requestAnimationFrame: callback => { const id = ++nextFrame; frames.set(id, callback); return id; },
        cancelAnimationFrame: id => frames.delete(id), fetch: async (url, request) => {
            posts.push({ url, form: Object.fromEntries(request.body), credentials: request.credentials });
            if (options.networkError) throw new TypeError('Network unavailable');
            const reply = options.reply ? options.reply(posts) : { data: success };
            return { ok: !reply.status || reply.status < 400, status: reply.status || 200, redirected: !!reply.redirected,
                json: async () => { if (reply.invalidJson) throw new SyntaxError(); return reply.data; } };
        } });
    return { get, track, media, document, window, posts, async scan() {
        await get('startQrCamera').click();
        const callbacks = [...frames.values()]; frames.clear();
        callbacks.forEach(callback => callback(1000));
        await settle();
    }, frame() { const callbacks = [...frames.values()]; frames.clear(); callbacks.forEach(callback => callback(4000)); },
    setDecoded(value) { decodedUrl = value; } };
}
const success = { success: true, message: 'Đã ghi nhận vào ca lúc 08:30:01.', loai: 'Vào', hoTen: 'Nguyễn Minh An',
    maNhanVienCode: 'NV004', tenCa: 'Ca sáng', ngayLam: '08/12/2026', batDau: '08:00', ketThuc: '14:00' };

(async () => {
    assert.equal(parse(tokenUrl, origin, origin), tokenUrl);
    assert.equal(parse('http://localhost:5156/ChamCong/Quet?token=x', origin, origin), origin + '/ChamCong/Quet?token=x');
    assert.equal(parse('https://public.test/ChamCong/Quet?token=x', origin, 'https://public.test'),
        'https://public.test/ChamCong/Quet?token=x');
    checks += 3;
    for (const invalid of ['not a url', 'javascript:alert(1)', 'https://other.test/ChamCong/Quet?token=x',
        origin + '/Account/Login', origin + '/ChamCong/Quet', origin + '/ChamCong/Quet?token=',
        tokenUrl + '&token=second', tokenUrl + '&returnUrl=elsewhere', tokenUrl + '#extra',
        'https://user:pass@restaurant.test/ChamCong/Quet?token=x', origin + '/ChamCong/Quet?token=' + 'x'.repeat(4097)]) {
        assert.throws(() => parse(invalid, origin, origin), undefined, invalid); checks++;
    }
    const view = fs.readFileSync(path.resolve(__dirname, '../../DACS_Nhom19/Views/ChamCong/QuetQr.cshtml'), 'utf8');
    assert.doesNotMatch(view, /type\s*=\s*["']file|qrPhoto|capture\s*=/i);
    assert.doesNotMatch(source, /FileReader|createObjectURL|qrPhoto|location\.assign/);
    checks++;
    const ok = fixture();
    await ok.scan();
    assert.equal(ok.posts.length, 1);
    assert.deepEqual(ok.posts[0], { url: '/ChamCong/QuetTrucTiep',
        form: { token: 'one-use-token', __RequestVerificationToken: 'csrf-value' }, credentials: 'same-origin' });
    assert.equal(ok.get('qrAttendanceReceipt').hidden, false);
    assert.match(ok.get('qrReceiptEmployee').textContent, /NV004/);
    assert.match(ok.get('qrReceiptShift').textContent, /Ca sáng/);
    assert.match(ok.get('qrScannerStatus').textContent, /đã lưu chấm công thành công/);
    assert.equal(ok.track.stopped, true);
    assert.equal(ok.get('qrCameraVideo').srcObject, null);
    checks++;
    const selection = fixture({ reply: posts => ({ data: posts.length === 1 ? { requiresSelection: true,
        hoTen: 'An', loai: 'Vào', assignments: [
            { maPhanCong: 8, tenCa: 'Ca sáng', ngayLam: '08/12/2026', batDau: '08:00', ketThuc: '14:00' },
            { maPhanCong: 9, tenCa: 'Ca hỗ trợ', ngayLam: '08/12/2026', batDau: '08:00', ketThuc: '12:00' }
        ] } : success }) });
    await selection.scan();
    assert.equal(selection.get('qrShiftSelection').hidden, false);
    assert.equal(selection.get('qrAttendanceReceipt').hidden, true);
    assert.equal(selection.posts.length, 1);
    assert.equal(selection.get('qrShiftChoices').children.length, 2);
    await selection.get('qrShiftChoices').children[1].click(); await settle();
    assert.equal(selection.posts.length, 2);
    assert.equal(selection.posts[1].form.maPhanCong, '9');
    assert.equal(selection.posts[1].form.token, 'one-use-token');
    assert.equal(selection.get('qrAttendanceReceipt').hidden, false);
    checks++;
    for (const reply of [
        { status: 409, data: { success: false, message: 'QR đã được sử dụng.' } },
        { status: 500, data: success },
        { status: 200, data: { success: 'yes' } },
        { status: 200, data: null },
        { status: 200, invalidJson: true },
        { status: 200, redirected: true }
    ]) {
        const failed = fixture({ reply: () => reply }); await failed.scan();
        assert.equal(failed.get('qrAttendanceReceipt').hidden, true);
        assert.equal(failed.get('startQrCamera').disabled, false);
        assert.match(failed.get('qrScannerStatus').className, /warning/);
        checks++;
    }
    const network = fixture({ networkError: true }); await network.scan();
    assert.equal(network.get('qrAttendanceReceipt').hidden, true);
    assert.match(network.get('qrScannerStatus').textContent, /kiểm tra lịch sử chấm công trước khi quét lại/);
    checks++;
    for (const [cameraError, expected] of [['NotAllowedError', /quyền camera/],
        ['NotFoundError', /không có camera/], ['NotReadableError', /Camera đang bận/]]) {
        const failed = fixture({ cameraError }); await failed.scan();
        assert.equal(failed.posts.length, 0); assert.equal(failed.get('startQrCamera').disabled, false);
        assert.match(failed.get('qrScannerStatus').textContent, expected);
        checks++;
    }
    const insecure = fixture({ secure: false });
    assert.equal(insecure.get('startQrCamera').disabled, true);
    assert.match(insecure.get('qrScannerStatus').textContent, /HTTPS/);
    const unsupported = fixture({ unsupported: true });
    assert.equal(unsupported.get('startQrCamera').disabled, true);
    checks++;
    const hidden = fixture(); await hidden.get('startQrCamera').click();
    hidden.document.hidden = true; hidden.document.handlers.visibilitychange();
    assert.equal(hidden.track.stopped, true); assert.equal(hidden.get('qrCameraVideo').srcObject, null);
    assert.equal(hidden.posts.length, 0);
    checks++;
    let grant;
    const permission = fixture({ cameraPromise: new Promise(resolve => { grant = resolve; }) });
    const waiting = permission.get('startQrCamera').click(); await settle();
    permission.document.hidden = true; permission.document.handlers.visibilitychange();
    grant(permission.media); await waiting;
    assert.equal(permission.track.stopped, true); assert.equal(permission.posts.length, 0);
    checks++;
    const foreign = fixture({ decodedUrl: 'https://attacker.test/ChamCong/Quet?token=x' });
    await foreign.scan();
    assert.equal(foreign.posts.length, 0); assert.equal(foreign.track.stopped, false);
    assert.match(foreign.get('qrScannerStatus').textContent, /website khác/);
    foreign.setDecoded(tokenUrl); foreign.frame(); await settle();
    assert.equal(foreign.posts.length, 1);
    checks++;
    console.log('PASS ' + checks + ' scanner checks: strict QR links, no photo input, automatic POST, assignment selection, server-only success, failure/network handling, permissions, HTTPS and camera cleanup.');
})().catch(error => { console.error(error); process.exitCode = 1; });
