(() => {
    'use strict';
    const root = document.getElementById('diningOrder');
    if (!root) return;
    const catalog = new Map(JSON.parse(document.getElementById('orderCatalog').textContent).map(x => [x.id, x]));
    const addForm = document.getElementById('addDishForm');
    const sendForm = document.getElementById('sendOrderForm');
    const tbody = document.getElementById('draftRows');
    const status = document.getElementById('orderStatus');
    const sendButton = document.getElementById('sendOrderButton');
    const clearButton = document.getElementById('clearDraftButton');
    const storageKey = root.dataset.storageKey;
    let rows = [], sending = false, uncertain = false, unavailable = new Set();
    function uuid() {
        const bytes = new Uint8Array(16);
        if (window.crypto?.getRandomValues) crypto.getRandomValues(bytes);
        else for (let i=0; i<16; i++) bytes[i] = Math.floor(Math.random()*256);
        bytes[6]=(bytes[6]&15)|64; bytes[8]=(bytes[8]&63)|128;
        const hex=[...bytes].map(x=>x.toString(16).padStart(2,'0')).join('');
        return `${hex.slice(0,8)}-${hex.slice(8,12)}-${hex.slice(12,16)}-${hex.slice(16,20)}-${hex.slice(20)}`;
    }
    let requestId = uuid();
    function tell(text, error=false) {
        status.hidden=false; status.textContent=text;
        status.className=error?'alert alert-warning':'alert alert-info';
    }
    function save() {
        try { sessionStorage.setItem(storageKey,JSON.stringify({requestId,rows,uncertain})); }
        catch { tell('Trình duyệt chưa lưu được danh sách tạm. Giữ trang này mở cho đến khi gửi xong.',true); }
    }
    try {
        const saved=JSON.parse(sessionStorage.getItem(storageKey)||'null');
        if (saved && /^[0-9a-f-]{36}$/i.test(saved.requestId) && Array.isArray(saved.rows)) {
            rows=saved.rows.filter(x=>Number.isInteger(x.id)&&Number.isInteger(x.qty)&&x.qty>=1&&x.qty<=99&&typeof x.note==='string'&&x.note.length<=255).slice(0,50);
            requestId=saved.requestId; uncertain=!!saved.uncertain;
        }
    } catch { /* Ignore an invalid browser draft; never submit it automatically. */ }
    const money = value => new Intl.NumberFormat('vi-VN',{maximumFractionDigits:0}).format(value)+' ₫';
    const element = (tag,text,cls) => { const e=document.createElement(tag); if(text!==undefined)e.textContent=text; if(cls)e.className=cls; return e; };
    function controls() {
        for (const control of root.querySelectorAll('#addDishForm input,#addDishForm select,#addDishForm button,#sendOrderForm input:not([type="hidden"]),#sendOrderForm textarea,#sendOrderForm button')) {
            control.disabled=sending||uncertain;
        }
        document.getElementById('addDishButton').disabled=sending||uncertain||!document.getElementById('MaMon').options.length;
        sendButton.disabled=sending||!rows.length;
        clearButton.disabled=sending||uncertain||!rows.length;
        sendButton.textContent=sending?'Đang gửi…':uncertain?'Gửi lại / kiểm tra kết quả':'Gửi cả danh sách tới bếp';
    }
    function totals() {
        document.getElementById('draftCount').textContent=String(rows.length);
        document.getElementById('draftTotal').textContent=money(rows.reduce((sum,x)=>sum+(catalog.get(x.id)?.price||0)*x.qty,0));
        controls();
    }
    function render() {
        tbody.replaceChildren();
        if (!rows.length) {
            const row=element('tr'); const cell=element('td','Chưa có món trong danh sách.','text-muted text-center'); cell.colSpan=4; row.append(cell); tbody.append(row);
        }
        rows.forEach((item,index)=>{
            const dish=catalog.get(item.id);
            const row=element('tr'); row.dataset.draftIndex=String(index);
            if (!dish?.available || unavailable.has(item.id)) row.className='table-warning';
            const description=element('td'); description.append(element('strong',dish?.name||`Món #${item.id}`));
            if (!dish?.available || unavailable.has(item.id)) description.append(element('div','Món vừa hết hoặc ngừng bán, cần bỏ/đổi món.','text-danger small'));
            const note=element('input'); note.type='text'; note.maxLength=255; note.value=item.note;
            note.className='form-control form-control-sm mt-2'; note.setAttribute('aria-label','Ghi chú '+(dish?.name||'món'));
            note.addEventListener('input',()=>{item.note=note.value; save();}); description.append(note);
            const quantityCell=element('td'); const quantity=element('input');
            quantity.type='number'; quantity.required=true; quantity.min='1'; quantity.max='99'; quantity.step='1'; quantity.value=String(item.qty);
            quantity.className='form-control form-control-sm'; quantity.setAttribute('aria-label','Số lượng '+(dish?.name||'món'));
            const subtotal=element('td',money((dish?.price||0)*item.qty),'text-end');
            quantity.addEventListener('input',()=>{
                const qty=Number(quantity.value);
                if (Number.isInteger(qty)&&qty>=1&&qty<=99) { item.qty=qty; subtotal.textContent=money((dish?.price||0)*qty); save(); totals(); }
            });
            quantityCell.append(quantity);
            const removeCell=element('td'); const remove=element('button','Bỏ','btn btn-sm btn-outline-danger'); remove.type='button';
            remove.addEventListener('click',()=>{rows.splice(index,1); save(); render();}); removeCell.append(remove);
            row.append(description,quantityCell,subtotal,removeCell); tbody.append(row);
        });
        totals();
    }
    addForm.addEventListener('submit',event=>{
        event.preventDefault(); if(sending||uncertain||!addForm.reportValidity())return;
        const id=Number(document.getElementById('MaMon').value);
        const qty=Number(document.getElementById('SoLuong').value);
        const note=document.getElementById('GhiChu').value.trim();
        if(!catalog.get(id)?.available || !Number.isInteger(qty)||qty<1||qty>99)return;
        const duplicate=rows.find(x=>x.id===id&&x.note.trim()===note);
        if(duplicate) {
            if(duplicate.qty+qty>99) {tell('Tổng số lượng của cùng món và ghi chú không được vượt 99.',true);return;}
            duplicate.qty+=qty;
        } else {
            if(rows.length>=50) {tell('Mỗi lần gửi tối đa 50 dòng món.',true);return;}
            rows.push({id,qty,note});
        }
        document.getElementById('SoLuong').value='1'; document.getElementById('GhiChu').value='';
        status.hidden=true; save(); render();
    });
    clearButton.addEventListener('click',()=>{if(sending||uncertain)return; rows=[];requestId=uuid();save();render();});
    sendForm.addEventListener('submit',async event=>{
        event.preventDefault(); if(sending||!rows.length||!sendForm.reportValidity())return;
        const data=new FormData(sendForm); data.set('MaYeuCau',requestId);
        rows.forEach((item,i)=>{data.set(`MonAn[${i}].MaMon`,String(item.id));data.set(`MonAn[${i}].SoLuong`,String(item.qty));data.set(`MonAn[${i}].GhiChu`,item.note);});
        sending=true; uncertain=true; save();controls(); tell('Đang gửi toàn bộ danh sách tới bếp…');
        try {
            const response=await fetch(sendForm.action,{method:'POST',body:data,credentials:'same-origin',headers:{'Accept':'application/json'}});
            if(!response.headers.get('content-type')?.includes('application/json')) {
                throw new Error('Chưa nhận được xác nhận. Kiểm tra kết nối hoặc phiên đăng nhập rồi gửi lại để kiểm tra kết quả.');
            }
            const result=await response.json();
            if(!response.ok || !result.success) {
                uncertain=false; unavailable=new Set(result.unavailableDishIds||[]);
                tell(result.message||'Chưa gửi được danh sách. Vui lòng kiểm tra và thử lại.',true);save();render();return;
            }
            try { sessionStorage.removeItem(storageKey); } catch { /* The confirmed order is already saved on the server. */ }
            rows=[]; uncertain=false;
            location.reload();
        } catch(error) {
            tell(error.message||'Chưa nhận được xác nhận. Bấm gửi lại để kiểm tra; hệ thống không tạo phiếu trùng cho cùng yêu cầu.',true);
            save();
        } finally {sending=false;controls();}
    });
    const closeTableForm = root.querySelector('form[action*="/BanAn/DongBan/"]');
    closeTableForm?.addEventListener('submit', event => {
        if ((rows.length || uncertain) && !window.confirm('Danh sách còn món chưa gửi hoặc chưa được xác nhận. Đóng bàn sẽ bỏ danh sách này. Bạn có muốn tiếp tục?')) {
            event.preventDefault();
        }
    });
    render();
    if(uncertain)tell('Lần gửi trước chưa nhận được xác nhận. Bấm “Gửi lại / kiểm tra kết quả” trước khi sửa danh sách.',true);
    setInterval(()=>{
        const tag=document.activeElement?.tagName;
        const hasUnaddedInput=document.getElementById('GhiChu').value.trim()||document.getElementById('SoLuong').value!=='1';
        if(!document.hidden&&!rows.length&&!sending&&!uncertain&&!hasUnaddedInput&&!['INPUT','SELECT','TEXTAREA'].includes(tag))location.reload();
    },15000);
})();
