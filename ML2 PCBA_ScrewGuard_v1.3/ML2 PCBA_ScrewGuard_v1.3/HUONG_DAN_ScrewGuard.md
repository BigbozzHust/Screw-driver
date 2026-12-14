# ML2 PCBA – ScrewUI + ScrewGuard v1.3 (giữ nguyên exe gốc)

## 0. Phiên bản
- **v1.3:** trang Product: thêm vít theo task đã chọn, kéo-thả vít, menu chuột phải tiếng Anh, kiểm tra task đặt và task driver chạy (cột *Planned task* + log `TaskCheck`).
- **v1.2:** giữ nguyên exe gốc, mở bằng `ScrewUI_Guard.exe`.

### Khác gì so với v1.1
- **`ScrewUI.exe` là file gốc của hãng, không sửa một byte nào** (SHA-256 trùng bản gốc).
- Thêm **`ScrewUI_Guard.exe`**: chương trình khởi động. Nó mở `ScrewUI.exe` gốc trong cùng tiến trình, rồi gắn ScrewGuard vào các nút và sự kiện của chính ScrewUI.
- **Từ nay phải mở bằng `ScrewUI_Guard.exe`.** Mở trực tiếp `ScrewUI.exe` thì chạy như bản gốc, **không có** các chức năng bên dưới.
- Chức năng giống v1.1. Các bản trước (exe đã vá) không dùng nữa.

| File | Vai trò |
|---|---|
| `ScrewUI.exe` | Bản gốc của hãng (không sửa) |
| `ScrewUI_Guard.exe` + `ScrewUI_Guard.exe.config` | Chương trình khởi động, dùng thay cho ScrewUI.exe |
| `ScrewGuard.dll` | Chức năng bổ sung |
| `_Source_ScrewGuard\` | Mã nguồn và bộ test để IT xem xét (không cần để chạy) |

SHA-256:
- ScrewUI.exe `2b4bb58a511585b8a8e1bcda7d7ebb57daedcc09c64a9ca4d47400a3ee1b5412` (gốc)
- ScrewUI_Guard.exe `13281c2e454da64a9effeffd3cf514fb9b8b20b6d7b188b70bed2c54929b68db`
- ScrewGuard.dll `beb7c6ea67b04233b585476a3407810dd485becb74f09cfa0ff4f3dc33e074c1`

## 1. Chức năng
**Tự đăng xuất & mật khẩu thông số**
- **Tự đăng xuất về Operator** khi không thao tác 5 phút, hoặc khi rời trang Para về Home. Nếu máy đang chạy sản phẩm thì đợi chạy xong mới đăng xuất.
- **Hỏi mật khẩu thông số** khi:
  - bắt đầu sửa ô thông số (Tighten/Loosen/Free, Step, tab Control, ô Hide);
  - Import .pro, Import chuỗi sản phẩm;
  - DownLoad, Save (flash), Recovery;
  - Thêm/Xóa Task.
- **Thời hạn:** nhập 1 lần dùng được tới khi rời Para. Nhập sai 5 lần thì khóa 60 giây.
- **Đổi mật khẩu:** Develop → **Parameter password...** → nhập mật khẩu cũ / mới (hiển thị `****`) → giữ nút Save 3 giây.

**Luôn xuất biểu đồ + thông số**, kể cả khi tắt Upload:
- Đường dẫn: `ScrewReport\<ngày>\<SN>_<giờ>\`. Mặc định là `C:\Screwdiver\ScrewReport`, đổi trong Para → Control Limit.
- Gồm `report.csv` (giá trị, giới hạn, P/F của từng vít, cùng công thức với dữ liệu gửi MES), ảnh và dữ liệu biểu đồ của từng vít.

**After scan**
- Quét mã **không khớp sản phẩm nào** thì báo "No product please new" và **không chạy** (ScrewUI gốc vẫn chạy với sản phẩm trước).
- Khi máy rảnh, cứ 3 giây ScrewGuard kiểm tra driver. Nếu driver đang bật thì tắt lại và ghi log `AfterScan: ...`.

**Control Limit (Upper/Lower)**
- **Cài đặt:** Para → **Control Limit**. Có ô bật/tắt; mỗi Task có CL Lower/Upper, phải nằm trong Spec. Lưu cần mật khẩu.
- **Cảnh báo:** vít OK vượt CL thì hiện popup vàng, không có nút X, phải nhập mật khẩu mới đóng được. Popup không dừng máy.

**Trang Product (v1.3)**
- **Thêm vít theo task:**
  1. Chọn task ở ô **Task** (cạnh nút *Add*).
  2. Bấm **Start to add screws**. Nút sẽ đổi thành `Adding: Task N (click picture)`.
  3. Click lên hình tại vị trí cần thêm vít. Mỗi vít mang task đang chọn; có thể đổi task giữa chừng.
  4. Bấm **Stop add** hoặc chuột phải để kết thúc.
- **Di chuyển vít:** nhấn giữ chuột trái lên vít, kéo tới vị trí mới rồi thả. Click thường (không kéo) không làm vít di chuyển.
- **Sửa task của vít đã có:** sửa cột Task trong bảng, hoặc chuột phải → *Set task*.
- **Lưu:** bấm **Save** của trang Product để lưu vào máy, giống cách sửa cũ của ScrewUI. Chưa Save mà tắt chương trình đột ngột thì mất thay đổi.
- **Kiểm tra task:**
  - Trước mỗi vít, ScrewUI gửi đúng task của vít đó xuống driver.
  - ScrewGuard so task đặt trong Product với task driver báo đã chạy. Nếu khác, log ghi `TaskCheck: screw N planned task X but driver reports task Y`.
  - `report.csv` có 2 cột: *Task* (driver chạy) và *Planned task* (đã đặt).

## 2. Cài đặt
> Thử khi line dừng; làm theo quy trình MOC. Vẫn nên báo IT về 2 file mới (SHA-256 ở trên).

**Máy đang chạy (khuyến nghị):**
1. Đóng ScrewUI.
2. Copy **3 file** `ScrewUI_Guard.exe`, `ScrewUI_Guard.exe.config`, `ScrewGuard.dll` vào thư mục chương trình trên máy, **cùng chỗ với ScrewUI.exe**.
   - **Không chép đè `AppSet`**: AppSet trong gói là bản chụp ngày 04/11/2026, chép đè sẽ mất cài đặt, thông số và user hiện tại của máy.
   - Nếu máy đang dùng exe đã vá (v1.0/v1.1): chép lại `ScrewUI.exe` gốc của gói này đè lên.
3. Tạo shortcut ra Desktop cho **`ScrewUI_Guard.exe`**. Xóa hoặc đổi shortcut cũ đang trỏ vào `ScrewUI.exe`.
4. Mở bằng shortcut mới. Lần đầu: đặt mật khẩu tại Develop → Parameter password... (chưa có mật khẩu mặc định).

**Máy trống:** copy cả thư mục, kiểm tra lại AppSet (cổng COM, MES, đường dẫn lưu).

**Ngăn mở nhầm ScrewUI.exe (không có bảo vệ):**
- Chỉ để shortcut `ScrewUI_Guard.exe` cho người vận hành.
- Nếu ScrewUI.exe đang chạy, `ScrewUI_Guard.exe` sẽ báo và không mở thêm.
- Muốn chặn hẳn thì nhờ IT đặt quyền chạy file (AppLocker/Software Restriction) chỉ cho `ScrewUI_Guard.exe`.

## 3. Kiểm tra trên máy (OK/NG)
| # | Thao tác | Mong đợi |
|---|---|---|
| 1 | Giải nén gói | `ScrewUI.exe` và `ScrewUI_Guard.exe` đều còn (không bị phần mềm diệt virus xóa) |
| 2 | Mở `ScrewUI_Guard.exe` | Giao diện ScrewUI bình thường; Para có nút **Control Limit**; Logs có `ParamGuard: launcher mode` |
| 3 | Develop → Parameter password... | Đặt mật khẩu (giữ 3 giây) |
| 4 | Engineer → Para → sửa Target torque | Hỏi mật khẩu; Cancel thì không sửa được |
| 5 | DownLoad / Save / Import / Recovery khi chưa nhập mật khẩu | Hỏi mật khẩu; Cancel thì không làm gì |
| 6 | Para → Home | Tự về Operator |
| 7 | Không chạm chuột/phím 5 phút | Tự về Operator |
| 8 | Tắt Upload, chạy 1 sản phẩm | Có thư mục ScrewReport với report.csv và biểu đồ |
| 9 | Quét mã không có trong danh sách sản phẩm | Báo "No product please new", không chạy |
| 10 | After scan: không quét, bấm cò | Không chạy |
| 11 | Control Limit: đặt CL, siết vít OK vượt CL | Popup vàng, đóng bằng mật khẩu |
| 12 | Chạy sản xuất vài chục sản phẩm | Không chậm, không lỗi truyền thông |
| 13 | Product: chọn Task 1 → Start to add screws → click 2 điểm trên hình | 2 vít mới ở đúng chỗ click, cột Task = 1 |
| 14 | Kéo một vít sang chỗ khác → Save → mở lại chương trình | Vít ở vị trí mới |
| 15 | Chạy sản phẩm có vít Task 0 và Task 1, mở report.csv | Cột Task (driver) trùng cột Planned task; nếu không trùng → xem mục 4 |

## 4. Lưu ý
- **Lỗi "Cannot load ScrewUI.exe ... Operation is not supported (0x80131515)":**
  - Nguyên nhân: file được giải nén từ zip tải về nên mang dấu "tải từ Internet".
  - Đã xử lý bằng dòng `loadFromRemoteSources` trong `ScrewUI_Guard.exe.config`, nên **phải copy kèm file .config này**.
  - Cách khác: trước khi giải nén, chuột phải file zip → Properties → tích **Unblock** → OK.
- **Nếu phần mềm diệt virus vẫn chặn `ScrewUI_Guard.exe`** (file mới, chưa ký số): gửi IT tên file và SHA-256 để cho phép. Không tự tắt phần mềm diệt virus.
- **Nếu tô vít vẫn chạy khi không quét mã** mà log không có `AfterScan: ...`, thì driver không dùng thanh ghi 3927 để chặn. Đây là cài đặt driver hoặc đi dây, cần hỏi nhà cung cấp.
- **Giám sát After Scan** đọc driver mỗi 3 giây khi máy rảnh. Nếu thấy lỗi truyền thông thì đặt `AfterScanGuard.Enabled=0` trong `AppSet\ScrewGuard.cfg`.
- **Bảo mật:** thư mục `MesData` (khi tích ô Log trong Network disk) ghi mật khẩu đăng nhập MES dạng chữ thường. Nên tắt Log khi không cần.
- **Nếu driver luôn chạy Task 0 dù vít đặt Task khác** (log có `TaskCheck`, cột Task ≠ Planned task):
  - Phần mềm đã gửi đúng task, nên vấn đề ở phía driver.
  - Kiểm tra trong driver: chế độ chọn task (bằng IO hay bằng truyền thông), Para → Tighten mục 16/18 (IO mode).
  - Kiểm tra Task 1…7 đã có thông số chưa (Para → chọn Task 1…).
  - Nếu vẫn không được thì hỏi nhà cung cấp driver.
- **Nếu cột Task và Planned task trùng nhau mà lực vẫn như Task 0:** Task 1… đang có thông số giống Task 0.
- **Nếu Planned task toàn 0:**
  - Sản phẩm đang chạy không phải sản phẩm đã sửa. Kiểm tra *Match* (DiscernCode) khi bật *Recipe by serial number match*.
  - Hoặc chưa bấm **Save**.
- **Đã kiểm tra:**
  - ILVerify: launcher và DLL **0 lỗi IL**.
  - Test **72/72 đạt** trên môi trường giả lập: 29 test cho luồng launcher và trang Product (dùng ScrewUI/DrawPoint giả có cùng cấu trúc với bản thật), 43 test cho các chức năng.
  - **Chưa chạy trên máy thật**, nên phải làm mục 3 trước khi đưa vào sản xuất.

## 5. Gỡ bỏ
Mở lại bằng `ScrewUI.exe` (bản gốc) và xóa shortcut `ScrewUI_Guard.exe`. Có thể xóa `ScrewUI_Guard.exe`, `.config`, `ScrewGuard.dll`, `AppSet\ParamGuard.cfg`, `AppSet\ScrewGuard.cfg`.
