const {createRequire}=require('node:module');
const req=createRequire('C:/Users/Admin/.cache/codex-runtimes/codex-primary-runtime/dependencies/node/package.json');
const {Workbook,SpreadsheetFile}=req('@oai/artifact-tool');
const fs=require('node:fs/promises');
(async()=>{
 const wb=Workbook.create();
 const accounts=[['Tài khoản','Mật khẩu demo','Vai trò','Ghi chú'],['demo_admin','Demo123!','Admin','Chỉ DB demo'],['test_manager','Demo123!','Quản lý','Nhân sự giả lập'],['test_kitchen','Demo123!','Bếp','Nhân sự giả lập'],...Array.from({length:8},(_,i)=>[`test_staff${String(i+1).padStart(2,'0')}`,'Demo123!','Nhân viên','Có lịch -7 đến +14 ngày từ lúc seed'])];
 const sheets={'Tai khoan':accounts,'Huong dan':[['Mục','Thông tin'],['Website','http://ecopettoys.io.vn - HTTPS sau khi trỏ DNS'],['Chạy local','DiningDemo=true; DiningDemoFile=restaurant-test.db; dotnet run --project DACS_Nhom19'],['Dữ liệu','10 nhân viên giả lập; 20 bàn; 3 ca; 176 phân công'],['Mật khẩu','Chỉ dùng demo. Không dùng dữ liệu thật hoặc mật khẩu cá nhân.'],['Menu','30 món và giá giả lập theo xác nhận của chủ project.'],['Kiểm thử','90 nghiệp vụ + 31 scanner; 36 trang Chrome qua 4 vai trò.'],['DNS A @','180.93.48.106'],['DNS CNAME www','ecopettoys.io.vn'],['HTTPS/QR camera','Cần trỏ DNS rồi cấp chứng chỉ để điện thoại dùng camera.']],...JSON.parse(await fs.readFile('qa/demo-data.json','utf8'))};
 for(const [name,rows] of Object.entries(sheets)){const s=wb.worksheets.add(name); s.getRange(`A1:${String.fromCharCode(64+rows[0].length)}${rows.length}`).values=rows; s.getRange('A:D').format.columnWidth=28; s.getRange('A1:D1').format.fill='#DCEAF7';}
 await fs.mkdir('outputs/test-data',{recursive:true});
 await (await SpreadsheetFile.exportXlsx(wb)).save('outputs/test-data/TaiKhoan_Test.xlsx');
 const png=await wb.render({sheetName:'Tai khoan',range:'A1:D12',scale:1,format:'png'});await fs.writeFile('qa/workbook-preview.png',Buffer.from(await png.arrayBuffer()));
 console.log('Exported workbook and preview');
})().catch(e=>{console.error(e);process.exit(1)});
