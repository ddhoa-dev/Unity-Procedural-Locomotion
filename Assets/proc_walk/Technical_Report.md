# 🚀 Báo Cáo Kỹ Thuật: Hệ Thống Procedural Foot IK (AAA Standard)

> **Lưu ý:** Báo cáo này tổng hợp toàn bộ quy trình R&D (Nghiên cứu & Phát triển) hệ thống Di chuyển kết hợp IK cho nhân vật Hatsune Miku, từ những lỗi cơ bản nhất về Animation FBX cho đến các thuật toán toán học phức tạp để xử lý địa hình bậc thang.

## 1. Mục Tiêu Dự Án
Xây dựng hệ thống di chuyển **Animation + IK Bổ trợ (Cấp độ 2 nâng cao)**. Hệ thống cần đáp ứng:
- Giữ được độ mượt mà và nhịp điệu của Animation gốc (từ Mixamo).
- Hai bàn chân phải bám sát bề mặt địa hình gồ ghề (bậc thang, dốc) một cách thực tế.
- Khớp gối phải gập tự nhiên theo cơ sinh học, cơ thể (Hông) tự động hạ thấp khi bước trên bậc sâu.

---

## 2. Các Giai Đoạn Phát Triển & Xử Lý Lỗi

### Giai Đoạn 1: Xử lý Dữ liệu Hoạt Hình (Mixamo FBX & Root Motion)
**Vấn đề:** 
Khi import animation vào Unity, Miku bị lỗi "chạy nhanh hơn viên thuốc" (bỏ lại Character Controller ở phía sau) hoặc bay lơ lửng trên không.

**Giải quyết:**
- Chuyển đổi toàn bộ Rig của FBX từ `Generic` sang `Humanoid` để đồng bộ xương chuẩn.
- Sử dụng tính năng tải animation **"In Place"** từ Mixamo để cắt bỏ chuyển động Root Motion dư thừa.
- Thiết lập `Bake Into Pose` cho trục Y để khóa nhân vật không bị trôi lên/xuống theo trục dọc, giao lại toàn quyền kiểm soát trọng lực cho Character Controller.

### Giai Đoạn 2: Thử nghiệm Animation Rigging & Hiện tượng "Xuyên Đất"
**Phương pháp:** 
Sử dụng package `Animation Rigging` (Two Bone IK) của Unity để ép bàn chân chạm đất dựa trên tia Raycast.

**Vấn đề phát sinh:** 
Khi chân phải bước xuống bậc thấp, khoảng cách quá xa khiến chân bị với. Giải pháp đề ra là **hạ thấp xương Hông (Hips)** trong hàm `LateUpdate`. Tuy nhiên, điều này dẫn đến việc chân trái (đang đặt trên bậc cao) bị **đâm xuyên xuống lòng đất**.

**Phân tích Nguyên nhân (Execution Order):**
1. Cơ chế IK của Animation Rigging (`RigBuilder`) tính toán **trước** khi `LateUpdate` chạy.
2. Hệ thống IK đã bẻ cong gối để đặt bàn chân vừa khít lên bậc thang.
3. Ngay sau đó, `LateUpdate` của chúng ta kéo toàn bộ Hông xuống `0.5m`.
4. Vì chân là "con" của Hông, toàn bộ cái chân (vốn đã được đặt đúng vị trí) bị tịnh tiến tụt xuống lòng đất `0.5m`.

### Giai Đoạn 3: Kỹ thuật Counter-Offset & Khủng hoảng "Chân Thẳng Đuột"
**Phương pháp:** 
Để chống lại việc lún chân ở Giai đoạn 2, chúng ta áp dụng thuật toán **Counter-Offset (Bù trừ ngược)**: Nếu hông bị hạ xuống `0.5m`, ta sẽ chủ động đẩy Target IK của bàn chân **lên cao `0.5m`**.

**Vấn đề phát sinh:** 
Chân hết bị lún, nhưng chân phải trên bậc cao lại bị **thẳng đuột như khúc gỗ** và đâm xuyên gạch.

**Phân tích Nguyên nhân (IK Solver Failure):**
- Khi đẩy Target IK lên cao bù trừ, Target vô tình nằm **gần như trùng khớp** với vị trí của Hông.
- Thuật toán Two Bone IK gặp lỗi vì khoảng cách bằng 0. Do không có "Hint" (định hướng đầu gối), nó bỏ cuộc và trả về trạng thái mặc định: Chân duỗi thẳng đứng. Khi hông kéo xuống, cái chân thẳng đứng này tiếp tục đâm xuyên mặt đất.

---

## 3. Giải Pháp Tối Hậu: Native Unity Humanoid IK

Nhận ra những hạn chế cố hữu của việc cố gắng can thiệp vào `Animation Rigging` bằng code bên ngoài, dự án đã chuyển hướng sang sử dụng hệ thống lõi **Native Humanoid IK** của Unity thông qua hàm `OnAnimatorIK`.

### Các Đột Phá Kỹ Thuật (Breakthroughs):

**1. Giải quyết triệt để thứ tự thực thi (Execution Order)**
Bằng cách can thiệp vào `animator.bodyPosition` ngay bên trong `OnAnimatorIK`, chúng ta hạ thấp hông **TRƯỚC KHI** thuật toán bẻ gối hoạt động. Unity nhận diện được hông đang ở thấp, từ đó tự động tính toán góc bẻ gập gối một cách hoàn hảo theo cơ sinh học con người.

**2. Thuật toán bảo toàn độ nhấc chân (Foot Lift Preservation)**
Nếu chỉ ép bàn chân vào mặt đất, nhân vật sẽ trông như đang "trượt băng". Thuật toán tính toán độ chênh lệch:
* `Mặt đất ảo = Hông - Chiều dài chân`
* `Độ nhấc chân (Lift) = Vị trí chân Animation - Mặt đất ảo`
Sau đó cộng `Lift` này vào vị trí mặt đất thực tế. Nhờ vậy, dáng đi gốc (nhấc gót, nhấc mũi giày) được giữ nguyên 100%, tạo ra bước đi cực kỳ sống động nhưng vẫn đáp chuẩn xác lên mọi địa hình.

**3. Tự động hóa hoàn toàn (Zero-Setup)**
Script tự động dò tìm cấu trúc xương `LeftFoot`, `RightFoot` và `Hips` qua thư viện Humanoid nội bộ. Việc này loại bỏ hoàn toàn rủi ro người dùng vô tình gán nhầm khối Mesh 3D vào ô Xương, nguyên nhân gây đứt gãy hệ thống ở các bản trước.

---

## 4. Tổng Kết
Hệ thống di chuyển hiện tại đã đạt chuẩn **locomotion AAA**. Nhân vật Miku có thể di chuyển trên địa hình phẳng, leo cầu thang, đứng trên dốc nghiêng mà vẫn duy trì được tư thế đứng tự nhiên (chân thấp chân cao), không bị biến dạng khớp gối và không lún địa hình. Toàn bộ code gói gọn trong một script duy nhất, tối ưu hiệu suất và loại bỏ hoàn toàn các package thừa thãi.
