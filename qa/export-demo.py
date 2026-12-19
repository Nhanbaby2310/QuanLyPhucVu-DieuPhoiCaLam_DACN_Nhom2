"""Read only export of the local synthetic demo database for the test workbook."""
import sqlite3, json, pathlib
db = sqlite3.connect('file:DACS_Nhom19/App_Data/restaurant-test.db?mode=ro', uri=True)
tables = ['NhanVien', 'CaLam', 'PhanCongCa', 'DangKyCa', 'BanAns', 'MonAns', 'LuotPhucVus', 'PhieuGoiMons', 'ChiTietGoiMons', 'LichSuMons']
data = {}
for table in tables:
    cursor = db.execute('SELECT * FROM "' + table + '"')
    data[table] = [[c[0] for c in cursor.description]] + [list(row) for row in cursor.fetchall()]
pathlib.Path('qa/demo-data.json').write_text(json.dumps(data, ensure_ascii=False), encoding='utf-8')
print({name: len(rows)-1 for name, rows in data.items()})
