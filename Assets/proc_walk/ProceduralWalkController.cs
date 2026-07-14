using UnityEngine;
using System;
using System.Collections;

namespace ProceduralWalk
{
    [Serializable]
    public class WalkPreset
    {
        [Header("Gait Params")]
        public float stride = 0.5f;
        public float stepHeightMul = 0.12f;
        public float stepDuration = 0.22f;
        
        [Header("Kinematic Prediction")]
        [Tooltip("Góc xoay tối đa (độ) được phép trượt trước khi bắt buộc phải nhấc chân")]
        public float turnDeadZone = 25f;
        [Tooltip("Hệ số nhân cho dự đoán xoay, giúp chân đặt đón đầu góc cua")]
        public float turnStepScale = 1.5f;
        public float stepReach = 0.25f;
        public float overshoot = 0.15f;
        
        [Header("Ground Detection")]
        public LayerMask groundLayer = ~0; // Mặc định là Everything
        [Tooltip("Độ cao bắn tia dò đất so với tâm thân xe (Y). Nên cao hơn lưng để leo thềm.")]
        public float raycastHeight = 2.0f;
        [Tooltip("Chiều dài tia bắn hướng xuống.")]
        public float raycastDepth = 4.0f;
    }

    [Serializable]
    public class FootState
    {
        public string name;
        [Tooltip("Target của Two Bone IK Constraint")]
        public Transform ikTarget;
        
        [Tooltip("Xương bàn chân thật (foot_l / foot_r). Dùng để tự động đồng bộ Target khi Play.")]
        public Transform footBone;
        
        [Tooltip("Nhóm bước (VD: Chân 1,3,5 là group 0; chân 2,4,6 là group 1 để xen kẽ Gait)")]
        public int groupIndex;
        
        [HideInInspector] public Vector3 homeOffset;
        [HideInInspector] public Vector3 plantedPosition;
        [HideInInspector] public float plantedYaw;
        
        [HideInInspector] public bool isStepping;
        [HideInInspector] public float stepT;
        [HideInInspector] public Vector3 stepFrom;
        [HideInInspector] public Vector3 stepTo;
    }

    public class ProceduralWalkController : MonoBehaviour
    {
        public WalkPreset preset;
        public FootState[] feet;
        
        private Vector3 prevPosition;
        private float prevYaw;
        
        private float linearRate;
        private float angularRate; // Degrees per second

        [Header("Body Alignment")]
        public Transform bodyVisuals;
        [Tooltip("Tốc độ xoay thân bọ rùa theo địa hình")]
        public float bodyAlignmentSpeed = 10f;

        private float initialBodyHeightFromGround;
        private bool initialized = false;

        private void Start()
        {
            // Chờ 1 frame để Animator/Humanoid Avatar ổn định xương xong rồi mới tính toán
            StartCoroutine(DelayedInit());
        }

        private IEnumerator DelayedInit()
        {
            // Chờ đúng 1 frame để Animator có thời gian đặt xương vào đúng vị trí Play-mode
            yield return null;

            prevPosition = transform.position;
            prevYaw = transform.eulerAngles.y;

            // Nếu người dùng chưa gán, tự động lấy object con đầu tiên (thường là 'root' xương)
            if (bodyVisuals == null && transform.childCount > 0)
            {
                bodyVisuals = transform.GetChild(0);
            }

            float avgFootY = 0;
            int validFeet = 0;

            foreach (var foot in feet)
            {
                if (foot.ikTarget != null)
                {
                    // NẾU có gán footBone (Humanoid), tự động kéo Target về đúng vị trí xương chân thật
                    if (foot.footBone != null)
                    {
                        foot.ikTarget.position = foot.footBone.position;
                        foot.ikTarget.rotation = foot.footBone.rotation;
                    }

                    // Lưu vị trí tương đối ban đầu của chân so với thân (Chính là khớp hông/vai)
                    foot.homeOffset = transform.InverseTransformPoint(foot.ikTarget.position);
                    foot.plantedPosition = GetGroundPosition(foot.ikTarget.position, transform.position.y);
                    foot.ikTarget.position = foot.plantedPosition;
                    foot.plantedYaw = prevYaw;
                    
                    avgFootY += foot.plantedPosition.y;
                    validFeet++;
                }
            }

            if (validFeet > 0)
            {
                initialBodyHeightFromGround = transform.position.y - (avgFootY / validFeet);
            }

            initialized = true;
        }

        private void Update()
        {
            if (!initialized) return; // Chờ DelayedInit() hoàn tất
            
            float dt = Time.deltaTime;
            if (dt <= 0) return;

            Vector3 currentPos = transform.position;
            float currentYaw = transform.eulerAngles.y;

            // 1. Tự tính toán vận tốc bằng Delta Transform (Bao quát CharacterController, NavMesh, Translate)
            Vector3 deltaPos = currentPos - prevPosition;
            linearRate = deltaPos.magnitude / dt;

            // Tính Delta Góc (-180 tới 180) để xác định vận tốc xoay
            float deltaYaw = Mathf.DeltaAngle(prevYaw, currentYaw);
            angularRate = deltaYaw / dt;

            prevPosition = currentPos;
            prevYaw = currentYaw;

            // 2. TÍNH TOÁN NGHIÊNG VÀ NÂNG THÂN BỌ (BODY ALIGNMENT) THEO ĐỊA HÌNH
            if (bodyVisuals != null)
            {
                Vector3 pFwd = Vector3.zero, pBack = Vector3.zero;
                Vector3 pLeft = Vector3.zero, pRight = Vector3.zero;
                int fwdCount = 0, backCount = 0, leftCount = 0, rightCount = 0;
                
                float currentAvgFootY = 0;
                int validFootCount = 0;

                foreach (var foot in feet)
                {
                    if (foot.ikTarget == null) continue;
                    
                    Vector3 pos = foot.ikTarget.position;
                    currentAvgFootY += pos.y;
                    validFootCount++;

                    // Phân loại chân trước/sau dựa trên homeOffset Z (Dùng 0.001f thay vì 0.1f để tránh lỗi scale)
                    if (foot.homeOffset.z > 0.001f) { pFwd += pos; fwdCount++; }
                    else if (foot.homeOffset.z < -0.001f) { pBack += pos; backCount++; }

                    // Phân loại chân trái/phải dựa trên homeOffset X
                    if (foot.homeOffset.x > 0.001f) { pRight += pos; rightCount++; }
                    else if (foot.homeOffset.x < -0.001f) { pLeft += pos; leftCount++; }
                }

                // Xử lý Xoay (Pitch & Roll)
                if (fwdCount > 0) pFwd /= fwdCount;
                if (backCount > 0) pBack /= backCount;
                if (leftCount > 0) pLeft /= leftCount;
                if (rightCount > 0) pRight /= rightCount;

                Vector3 vFwd = transform.forward;
                if (fwdCount > 0 && backCount > 0) vFwd = (pFwd - pBack).normalized;

                Vector3 vRight = transform.right;
                if (rightCount > 0 && leftCount > 0) vRight = (pRight - pLeft).normalized;

                Vector3 vUp = Vector3.Cross(vFwd, vRight).normalized;
                if (vUp.y < 0) vUp = -vUp; // Đảm bảo không bị lộn ngược

                // Tạo góc nghiêng mượt mà
                Quaternion targetRot = Quaternion.LookRotation(Vector3.ProjectOnPlane(transform.forward, vUp), vUp);
                bodyVisuals.rotation = Quaternion.Slerp(bodyVisuals.rotation, targetRot, dt * bodyAlignmentSpeed);

                // Xử lý Nâng hạ gầm (Body Height) để không cạ bụng vào đá
                if (validFootCount > 0)
                {
                    currentAvgFootY /= validFootCount;
                    // Tính Y mong muốn của bụng bọ rùa
                    float targetWorldY = currentAvgFootY + initialBodyHeightFromGround;
                    
                    // QUAN TRỌNG: Chỉ cho phép nâng gầm lên (targetLocalY >= 0), tuyệt đối không được hạ gầm xuống số âm.
                    // Vì nếu hạ xuống số âm, thân bọ sẽ bị tụt ra khỏi CharacterController và chìm vào trong đá!
                    float targetLocalY = Mathf.Max(0f, targetWorldY - transform.position.y);

                    Vector3 localPos = bodyVisuals.localPosition;
                    localPos.y = Mathf.Lerp(localPos.y, targetLocalY, dt * bodyAlignmentSpeed);
                    bodyVisuals.localPosition = localPos;
                }
            }

            // Đếm số chân đang bước trong mỗi nhóm (Gait Control)
            int group0Stepping = 0;
            int group1Stepping = 0;
            foreach (var foot in feet)
            {
                if (foot.isStepping)
                {
                    if (foot.groupIndex == 0) group0Stepping++;
                    else group1Stepping++;
                }
            }

            // 3. Cập nhật các chân
            for (int i = 0; i < feet.Length; i++)
            {
                var foot = feet[i];
                if (foot.ikTarget == null) continue;

                // Tâm khớp vai hiện tại (Dùng bodyVisuals.rotation để tính toán độ dốc địa hình)
                Quaternion refRotation = bodyVisuals != null ? bodyVisuals.rotation : transform.rotation;
                Vector3 idealPosition = currentPos + refRotation * foot.homeOffset;

                if (foot.isStepping)
                {
                    // Chân đang bay trên không
                    foot.stepT += dt / preset.stepDuration;
                    if (foot.stepT >= 1f)
                    {
                        foot.stepT = 1f;
                        foot.isStepping = false;
                        foot.plantedPosition = foot.stepTo;
                        foot.plantedYaw = currentYaw;
                    }

                    // Đường cong Parabol nhấc chân (sine wave) kết hợp nhảy qua chướng ngại vật cao
                    float baseHeight = preset.stride * preset.stepHeightMul * 3f;
                    float heightDiff = Mathf.Abs(foot.stepTo.y - foot.stepFrom.y); // Nếu đá cao, tự động nhấc chân cao thêm
                    float dynamicHeight = baseHeight + heightDiff * 0.8f;

                    float height = Mathf.Sin(foot.stepT * Mathf.PI) * dynamicHeight;
                    foot.ikTarget.position = Vector3.Lerp(foot.stepFrom, foot.stepTo, foot.stepT) + Vector3.up * height;
                }
                else
                {
                    // Chân đang giữ dưới đất
                    foot.ikTarget.position = foot.plantedPosition;

                    // Kiểm tra xem chân đã bị kéo tụt lại quá xa hoặc người chơi xoay xe quá gắt chưa
                    float distFromPlantedToIdeal = Vector3.Distance(foot.plantedPosition, idealPosition);
                    float yawDiff = Mathf.Abs(Mathf.DeltaAngle(foot.plantedYaw, currentYaw));

                    bool exceedsDeadZone = yawDiff > preset.turnDeadZone;
                    
                    // Tạo độ lệch (Stagger) dựa trên thứ tự chân để phá vỡ sự đồng đều (Robotic)
                    // Chân trước sẽ có ngưỡng nhấc khác chân sau, tạo cảm giác bước đuổi (Wave/Ripple)
                    float staggerOffset = (i % 3) * 0.15f; 
                    float staggeredThreshold = preset.stride * (0.55f + staggerOffset);
                    
                    bool exceedsDistance = distFromPlantedToIdeal > staggeredThreshold;

                    if (exceedsDistance || exceedsDeadZone)
                    {
                        // Kiểm tra nhịp (Gait) - Nếu nhóm khác đang bước thì ráng chờ, trừ khi mình đang ở nhóm đó
                        int otherGroupStepping = foot.groupIndex == 0 ? group1Stepping : group0Stepping;
                        int myGroupStepping = foot.groupIndex == 0 ? group0Stepping : group1Stepping;

                        // Điều kiện: Nhóm kia không có ai bước, HOẶC đang bị ép phải bước (Fallback an toàn)
                        if (otherGroupStepping == 0 || (myGroupStepping <= otherGroupStepping))
                        {
                            StartStep(foot, currentPos, currentYaw, deltaPos.normalized);
                            
                            // Tăng counter
                            if (foot.groupIndex == 0) group0Stepping++;
                            else group1Stepping++;
                        }
                    }
                }
            }
        }

        private void StartStep(FootState foot, Vector3 currentPos, float currentYaw, Vector3 moveDir)
        {
            foot.isStepping = true;
            foot.stepT = 0f;
            foot.stepFrom = foot.plantedPosition;

            // 3. Dự đoán Kinematic (Future Yaw) đón đầu góc xoay
            float predTime = preset.stepDuration * 0.75f;
            float futureYaw = currentYaw + angularRate * predTime * preset.turnStepScale;
            
            Quaternion futureRot = Quaternion.Euler(0, futureYaw, 0);
            Vector3 futureRotHome = futureRot * foot.homeOffset; // Xoay khớp vai theo góc tương lai

            // Vector bù trừ (Overshoot & Reach) dựa trên vận tốc thẳng
            float dirSign = Vector3.Dot(moveDir, transform.forward) >= -0.1f ? 1f : -1f;
            Vector3 ov = futureRot * new Vector3(0, 0, preset.stride * preset.overshoot * dirSign);
            float basePred = linearRate * predTime + preset.stride * preset.stepReach;

            // Điểm đặt chân tương lai (toPos) = Vị trí thân + Vai tương lai + Bù xoay + Bù tiến tới
            Vector3 toPos = currentPos + futureRotHome + ov + moveDir * basePred;

            // 4. Clamp sải chân tối đa (Đo khoảng cách từ chân đến khớp vai 'ideal' thay vì thân xe)
            Vector3 idealPosition = currentPos + Quaternion.Euler(0, currentYaw, 0) * foot.homeOffset;
            float maxStepDistXZ = preset.stride * 1.4f;
            
            // Lấy Delta trên mặt phẳng XZ (Bỏ trục Y)
            Vector3 dxS = toPos - idealPosition;
            dxS.y = 0; 

            if (dxS.magnitude > maxStepDistXZ)
            {
                // Clamp lại đúng trong vòng cung độ với tới của khớp vai
                dxS = dxS.normalized * maxStepDistXZ;
                toPos = idealPosition + dxS;
            }

            // 5. Raycast lấy Y thực tế của mặt đất ở vị trí toPos
            foot.stepTo = GetGroundPosition(toPos, currentPos.y);
        }

        private Vector3 GetGroundPosition(Vector3 xzTarget, float bodyY)
        {
            Vector3 rayOrigin = new Vector3(xzTarget.x, bodyY + preset.raycastHeight, xzTarget.z);
            
            // Bắn tia xuyên qua tất cả các vật thể
            RaycastHit[] hits = Physics.RaycastAll(rayOrigin, Vector3.down, preset.raycastDepth, preset.groundLayer);
            
            float highestValidY = float.MinValue;
            bool foundGround = false;

            foreach (var hit in hits)
            {
                // Quan trọng: BỎ QUA nếu tia raycast đập trúng chính cơ thể con bọ rùa!
                if (hit.collider.transform.IsChildOf(this.transform)) 
                    continue;

                // Tìm mặt đất cao nhất (phòng trường hợp có nhiều lớp gạch đá)
                if (hit.point.y > highestValidY)
                {
                    highestValidY = hit.point.y;
                    foundGround = true;
                }
            }

            if (foundGround)
            {
                return new Vector3(xzTarget.x, highestValidY, xzTarget.z);
            }

            // Fallback: Giả sử mặt đất nằm ở vị trí thấp nhất của tia raycast
            return new Vector3(xzTarget.x, bodyY + preset.raycastHeight - preset.raycastDepth, xzTarget.z);
        }
        
        private void OnDrawGizmos()
        {
            if (!Application.isPlaying || feet == null) return;
            
            foreach (var foot in feet)
            {
                if (foot.ikTarget == null) continue;
                
                Gizmos.color = foot.isStepping ? Color.green : Color.red;
                Gizmos.DrawWireSphere(foot.plantedPosition, 0.05f);
                
                if (foot.isStepping)
                {
                    Gizmos.color = Color.yellow;
                    Gizmos.DrawWireSphere(foot.stepTo, 0.05f);
                    Gizmos.DrawLine(foot.plantedPosition, foot.stepTo);
                }
            }
        }
    }
}
