using UnityEngine;

public class PhysicsDragAndDrop : MonoBehaviour
{
    public Camera mainCamera;
    public float springForce = 120f;
    public float springDamper = 12f;
    public float attractRadius = 8f;
    public float attractForce = 35f;

    private SpringJoint activeJoint;
    private GameObject anchorObject;
    private float dragDistance;
    private bool isDragging;

    private void Update()
    {
        if (Input.GetMouseButtonDown(0))
        {
            TryStartDrag();
        }

        if (Input.GetMouseButton(0) && isDragging)
        {
            UpdateDrag();
        }

        if (Input.GetMouseButtonUp(0) && isDragging)
        {
            StopDrag();
        }
    }

    private void FixedUpdate()
    {
        if (Input.GetMouseButton(1))
        {
            AttractToMouse();
        }
    }

    private void TryStartDrag()
    {
        Ray ray = mainCamera.ScreenPointToRay(Input.mousePosition);
        if (!Physics.Raycast(ray, out RaycastHit hit))
            return;

        if (!hit.rigidbody || hit.rigidbody.isKinematic)
            return;

        dragDistance = hit.distance;

        anchorObject = new GameObject("DragAnchor");
        anchorObject.transform.position = hit.point;
        Rigidbody anchorRb = anchorObject.AddComponent<Rigidbody>();
        anchorRb.isKinematic = true;

        activeJoint = anchorObject.AddComponent<SpringJoint>();
        activeJoint.connectedBody = hit.rigidbody;
        activeJoint.autoConfigureConnectedAnchor = false;
        activeJoint.anchor = Vector3.zero;
        activeJoint.connectedAnchor = hit.rigidbody.transform.InverseTransformPoint(hit.point);
        activeJoint.spring = springForce;
        activeJoint.damper = springDamper;
        activeJoint.maxDistance = 0.05f;

        isDragging = true;
    }

    private void UpdateDrag()
    {
        Ray ray = mainCamera.ScreenPointToRay(Input.mousePosition);
        anchorObject.transform.position = ray.GetPoint(dragDistance);
    }

    private void StopDrag()
    {
        isDragging = false;
        Destroy(anchorObject);
    }

    private void AttractToMouse()
    {
        Ray ray = mainCamera.ScreenPointToRay(Input.mousePosition);
        Plane playPlane = new Plane(Vector3.forward, Vector3.zero);
        if (!playPlane.Raycast(ray, out float enter))
            return;

        Vector3 targetPoint = ray.GetPoint(enter);
        Collider[] hits = Physics.OverlapSphere(targetPoint, attractRadius);

        for (int i = 0; i < hits.Length; i++)
        {
            Rigidbody rb = hits[i].attachedRigidbody;
            if (!rb || rb.isKinematic)
                continue;

            Vector3 dir = (targetPoint - rb.position).normalized;
            rb.AddForce(dir * attractForce, ForceMode.Force);
        }
    }
}
