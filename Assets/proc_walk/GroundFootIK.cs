using UnityEngine;

/// <summary>
/// CẤP 3: NATIVE UNITY IK (Bản Vá Lỗi Giật Đầu Gối - Knee Popping)
/// - Khóa cứng trục XZ theo Animation gốc (không Lerp) để tránh chân bị trễ nhịp.
/// - Ép định hướng đầu gối (Knee Hint) luôn gập về phía trước.
/// </summary>
[RequireComponent(typeof(Animator))]
public class GroundFootIK : MonoBehaviour
{
    [Header("Settings")]
    public float footYOffset = 0.12f; 
    public float hipsLerpSpeed = 15f;
    public float maxHipsOffset = 0.6f;
    public LayerMask groundLayer = ~0;
    public float rayLength = 2.0f;
    public bool alignToGround = true;
    public float footLerpSpeed = 20f;

    private Animator animator;
    private CharacterController cc;
    private float currentHipsOffset = 0f;
    private float defaultFootDrop = 0.9f;
    
    private Vector3 leftFootTarget, rightFootTarget;
    private Quaternion leftFootRot, rightFootRot;
    private bool initialized = false;

    private Transform leftKneeBone;
    private Transform rightKneeBone;

    void Start()
    {
        animator = GetComponent<Animator>();
        cc = GetComponent<CharacterController>();
        
        var rigBuilder = GetComponent<UnityEngine.Animations.Rigging.RigBuilder>();
        if (rigBuilder != null) rigBuilder.enabled = false;

        StartCoroutine(DelayedInit());
    }

    private System.Collections.IEnumerator DelayedInit()
    {
        yield return null;
        if (animator.isHuman)
        {
            Transform hips = animator.GetBoneTransform(HumanBodyBones.Hips);
            Transform leftFoot = animator.GetBoneTransform(HumanBodyBones.LeftFoot);
            leftKneeBone = animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg);
            rightKneeBone = animator.GetBoneTransform(HumanBodyBones.RightLowerLeg);

            if (hips != null && leftFoot != null)
            {
                defaultFootDrop = hips.position.y - leftFoot.position.y;
            }
        }
        initialized = true;
    }

    void Update()
    {
        if (animator && cc) {
            // Tốc độ di chuyển thực tế (Tiến/Lùi)
            float speed = new Vector3(cc.velocity.x, 0, cc.velocity.z).magnitude;
            
            // TRICK XỬ LÝ XOAY TẠI CHỖ (Turn in place)
            // Lấy phím A/D của người dùng
            float turnInput = Mathf.Abs(Input.GetAxis("Horizontal"));
            
            // Nếu xe đang đứng yên nhưng có ấn xoay, tạo một tốc độ "ảo" để ép Animator phát animation đi bộ
            if (speed < 0.1f && turnInput > 0.1f)
            {
                // Hệ số 2f là tốc độ animation đi bộ (có thể chỉnh to nhỏ tùy ý)
                speed = turnInput * 2f; 
            }

            animator.SetFloat("Speed", speed);
        }
    }

    void OnAnimatorIK(int layerIndex)
    {
        if (animator == null || !initialized) return;

        // 1. Dữ liệu nguyên bản
        Vector3 leftAnimPos = animator.GetIKPosition(AvatarIKGoal.LeftFoot);
        Vector3 rightAnimPos = animator.GetIKPosition(AvatarIKGoal.RightFoot);
        Vector3 hipsPos = animator.bodyPosition; 

        if (leftFootTarget == Vector3.zero) leftFootTarget = leftAnimPos;
        if (rightFootTarget == Vector3.zero) rightFootTarget = rightAnimPos;

        // 2. Dò tìm mặt đất
        bool leftHit = RaycastGround(leftAnimPos, hipsPos.y, out Vector3 leftGroundPos, out Vector3 leftNormal);
        bool rightHit = RaycastGround(rightAnimPos, hipsPos.y, out Vector3 rightGroundPos, out Vector3 rightNormal);

        // 3. Tính độ lún Hips
        float maxReach = 0f;
        if (leftHit) maxReach = Mathf.Max(maxReach, hipsPos.y - leftGroundPos.y);
        if (rightHit) maxReach = Mathf.Max(maxReach, hipsPos.y - rightGroundPos.y);

        float targetHipsOffset = 0f;
        if (maxReach > defaultFootDrop)
        {
            targetHipsOffset = defaultFootDrop - maxReach; 
            targetHipsOffset = Mathf.Clamp(targetHipsOffset, -maxHipsOffset, 0f);
        }
        currentHipsOffset = Mathf.Lerp(currentHipsOffset, targetHipsOffset, Time.deltaTime * hipsLerpSpeed);

        if (currentHipsOffset < -0.01f)
        {
            animator.bodyPosition = hipsPos + Vector3.up * currentHipsOffset;
        }

        // Hướng nhìn của nhân vật (dùng để chốt hướng gập đầu gối)
        Vector3 forwardDir = animator.bodyRotation * Vector3.forward;

        // 4. Áp dụng IK Bàn chân & Định hướng gối (Knee Hint)
        float virtualGroundY = hipsPos.y - defaultFootDrop; 

        if (leftHit)
        {
            float leftLift = Mathf.Max(0, leftAnimPos.y - virtualGroundY);
            Vector3 finalLeftPos = leftGroundPos + Vector3.up * leftLift;

            // FIX GIẬT GỐI 1: Chỉ Lerp trục Y cho mượt, KHÓA CỨNG trục XZ theo Animation để không bị trễ nhịp
            leftFootTarget.x = finalLeftPos.x;
            leftFootTarget.z = finalLeftPos.z;
            leftFootTarget.y = Mathf.Lerp(leftFootTarget.y, finalLeftPos.y, Time.deltaTime * footLerpSpeed);

            animator.SetIKPositionWeight(AvatarIKGoal.LeftFoot, 1f);
            animator.SetIKPosition(AvatarIKGoal.LeftFoot, leftFootTarget);

            // FIX GIẬT GỐI 2: Đẩy điểm neo đầu gối ra phía trước, ép gối gập thẳng
            if (leftKneeBone != null)
            {
                Vector3 leftKneeHint = leftKneeBone.position + forwardDir;
                leftKneeHint += Vector3.up * currentHipsOffset; // Kéo hint xuống theo hông
                animator.SetIKHintPositionWeight(AvatarIKHint.LeftKnee, 1f);
                animator.SetIKHintPosition(AvatarIKHint.LeftKnee, leftKneeHint);
            }

            if (alignToGround)
            {
                Quaternion animRot = animator.GetIKRotation(AvatarIKGoal.LeftFoot);
                Quaternion groundRot = Quaternion.FromToRotation(Vector3.up, leftNormal) * animRot;
                leftFootRot = Quaternion.Slerp(leftFootRot, groundRot, Time.deltaTime * footLerpSpeed);
                animator.SetIKRotationWeight(AvatarIKGoal.LeftFoot, 1f);
                animator.SetIKRotation(AvatarIKGoal.LeftFoot, leftFootRot);
            }
        }
        else 
        { 
            animator.SetIKPositionWeight(AvatarIKGoal.LeftFoot, 0f); 
            animator.SetIKHintPositionWeight(AvatarIKHint.LeftKnee, 0f);
        }

        if (rightHit)
        {
            float rightLift = Mathf.Max(0, rightAnimPos.y - virtualGroundY);
            Vector3 finalRightPos = rightGroundPos + Vector3.up * rightLift;

            // Chỉ Lerp Y, khóa cứng XZ
            rightFootTarget.x = finalRightPos.x;
            rightFootTarget.z = finalRightPos.z;
            rightFootTarget.y = Mathf.Lerp(rightFootTarget.y, finalRightPos.y, Time.deltaTime * footLerpSpeed);

            animator.SetIKPositionWeight(AvatarIKGoal.RightFoot, 1f);
            animator.SetIKPosition(AvatarIKGoal.RightFoot, rightFootTarget);

            // Set Knee Hint chân phải
            if (rightKneeBone != null)
            {
                Vector3 rightKneeHint = rightKneeBone.position + forwardDir;
                rightKneeHint += Vector3.up * currentHipsOffset;
                animator.SetIKHintPositionWeight(AvatarIKHint.RightKnee, 1f);
                animator.SetIKHintPosition(AvatarIKHint.RightKnee, rightKneeHint);
            }

            if (alignToGround)
            {
                Quaternion animRot = animator.GetIKRotation(AvatarIKGoal.RightFoot);
                Quaternion groundRot = Quaternion.FromToRotation(Vector3.up, rightNormal) * animRot;
                rightFootRot = Quaternion.Slerp(rightFootRot, groundRot, Time.deltaTime * footLerpSpeed);
                animator.SetIKRotationWeight(AvatarIKGoal.RightFoot, 1f);
                animator.SetIKRotation(AvatarIKGoal.RightFoot, rightFootRot);
            }
        }
        else 
        { 
            animator.SetIKPositionWeight(AvatarIKGoal.RightFoot, 0f); 
            animator.SetIKHintPositionWeight(AvatarIKHint.RightKnee, 0f);
        }
    }

    private bool RaycastGround(Vector3 footPos, float hipsY, out Vector3 groundPos, out Vector3 normal)
    {
        Vector3 origin = new Vector3(footPos.x, hipsY, footPos.z);
        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, rayLength, groundLayer);
        
        float bestY = -9999f;
        normal = Vector3.up;
        bool found = false;

        foreach (var hit in hits)
        {
            if (hit.collider.transform.IsChildOf(this.transform)) continue;
            if (hit.point.y > bestY)
            {
                bestY = hit.point.y;
                normal = hit.normal;
                found = true;
            }
        }

        groundPos = found ? new Vector3(footPos.x, bestY + footYOffset, footPos.z) : footPos;
        return found;
    }
}
