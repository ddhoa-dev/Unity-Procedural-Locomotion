# 🐞 Báo Cáo Kỹ Thuật: Hệ Thống Procedural Walk (Côn Trùng / Đa Túc)

> **Lưu ý:** Khác với Miku sử dụng Animation có sẵn (Data-Driven), chú bọ rùa sử dụng hệ thống **Procedural Animation 100% (Điều khiển bằng Toán học & Động lực học)**. Mọi cử động của chân, thân, và nhịp bước đều được tính toán theo thời gian thực (Real-time Kinematics) dựa trên vận tốc và địa hình.

## 1. Tổng Quan Hệ Thống (Fully Procedural Multi-Leg IK)
Hệ thống `ProceduralWalkController.cs` là một cỗ máy trạng thái (State Machine) cực kỳ phức tạp được thiết kế để điều khiển sinh vật có nhiều chân (6 chân của bọ rùa). 
Mục tiêu là mô phỏng lại cách côn trùng di chuyển ngoài đời thực: **Dáng đi bám địa hình, nhịp bước so le, và thân hình nghiêng theo độ dốc.**

---

## 2. Phân Tích Các Cơ Chế Lõi (Core Mechanics)

### 2.1. Nhịp Bước So Le (Alternating Tripod Gait)
- **Vấn đề:** Nếu tất cả 6 chân cùng nhấc lên một lúc, con bọ trông sẽ như một cỗ máy vô hồn (Robotic) hoặc bị trượt trên mặt đất.
- **Giải pháp:** Hệ thống chia 6 chân thành **2 Nhóm (Group 0 và Group 1)** xen kẽ nhau (Ví dụ: Chân Trái 1, Phải 2, Trái 3 thuộc Group 0). 
- **Logic chốt chặn:** Code quy định nghiêm ngặt: *Nhóm này chỉ được phép nhấc chân khi nhóm kia đã đặt chân vững vàng trên mặt đất.* Cơ chế này tạo ra dáng đi lạch bạch đặc trưng của côn trùng.
- **Độ lệch Stagger:** Một hằng số `staggerOffset = (i % 3) * 0.15f` được đưa vào để các chân trong cùng một nhóm cũng nhấc lên lệch nhau một phần nghìn giây, tạo hiệu ứng lan truyền (Ripple/Wave) cực kỳ tự nhiên.

### 2.2. Động Lực Học Thân Vỏ (Body Alignment & Ground Clearance)
Thân của bọ rùa không phải là một khối cứng đờ, nó phản ứng với địa hình thông qua thuật toán đo lường trọng tâm:
1. **Phân tích bề mặt (Surface Normal):** Hệ thống tính toán trung bình cộng vị trí của các chân Trước/Sau và Trái/Phải để suy ra 2 vector `vFwd` (Chiều dọc) và `vRight` (Chiều ngang). Bằng phép nhân vector (Cross Product), nó tìm ra được **hướng vuông góc thực tế của địa hình (vUp)**. Thân bọ rùa sau đó sẽ `Slerp` mượt mà để nghiêng theo dốc đá.
2. **Nâng gầm tự động (Ground Clearance):** Bằng cách lấy trung bình cộng độ cao Y của tất cả các chân, hệ thống sẽ đẩy thân bọ rùa (`bodyVisuals`) lên cao nếu nó đi vào vùng gồ ghề, ngăn chặn tuyệt đối hiện tượng bụng bọ rùa cọ xát và xuyên qua mặt đất.

### 2.3. Dự Đoán Tương Lai (Kinematic Prediction & Future Yaw)
Đây là phần não bộ thông minh nhất của thuật toán:
- Chân côn trùng không bước đến vị trí hiện tại, mà nó **bước đón đầu** hướng di chuyển.
- Tốc độ tiến (`linearRate`) và Tốc độ xoay (`angularRate`) được phân tích mỗi frame.
- **Tính toán tọa độ:** Khi bọ rùa ôm cua gấp, script sẽ tính góc xoay tương lai (`futureYaw = currentYaw + angularRate * predTime`). Chân sẽ được ném ra xa theo góc cua đó để làm trụ đỡ cơ thể, hệt như cách xe đua drift mở góc.
- Nếu bọ rùa chỉ xoay tại chỗ (ấn A/D), khoảng cách từ chân đến khớp vai sẽ bị kéo dãn. Vượt qua ngưỡng `turnDeadZone = 25 độ`, chân sẽ tự động nhấc lên và xoay lại góc cho chuẩn.

### 2.4. Đường Cong Parabol Thông Minh (Dynamic Stepping Arc)
Thay vì dùng Animation, cú nhấc chân được vẽ bằng một hàm lượng giác `Mathf.Sin(foot.stepT * Mathf.PI)`.
- **Thích ứng chướng ngại vật:** Nếu bậc đá phía trước cao hơn vị trí đứng hiện tại (`heightDiff`), hàm Sin sẽ tự động được cộng thêm độ cao. Con bọ sẽ nhấc chân cao hơn bình thường để "bước qua" tảng đá thay vì đá vào nó.

---

## 3. Tổng Kết
Hệ thống **Procedural Walk** của bọ rùa là một tác phẩm kỹ thuật đỉnh cao kết hợp giữa Toán Hình Học Không Gian và Kinematics. 
Nó biến một mô hình 3D vô hồn không có khung xương Animation thành một sinh vật sống động, có thể leo trèo, thích ứng với mọi loại địa hình phức tạp nhất, ôm cua mượt mà và nhún nhảy theo dốc núi mà không cần bất kỳ một file Animation FBX nào.
