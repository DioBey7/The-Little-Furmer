using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.EventSystems;

public class Character : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 5f;
    [SerializeField] private float rotationSpeed = 12f;
    [SerializeField] private float detectionRadius = 0.75f;
    [SerializeField] private Vector3 offset = new Vector3(0, 0, 0);
    [SerializeField] private Animator animator;

    private float deadzoneThreshold = 15f;
    private NavMeshAgent agent;
    private Vector2 startInputPos;
    private Vector2 currentInputPos;
    private bool isMoving;
    private bool inputStartedOnUi;
    private Vector3 moveDirection;
    private LayerMask borderLayer;

    private ItemCollecting itemCollecting;
    private List<IInteractableArea> interactables = new List<IInteractableArea>();

    private void Start()
    {
        borderLayer = LayerMask.GetMask("Border");
        agent = GetComponent<NavMeshAgent>();
        if (agent != null) agent.updateRotation = false;

        itemCollecting = GetComponent<ItemCollecting>();

        if (agent != null && !agent.isOnNavMesh)
        {
            if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 5.0f, NavMesh.AllAreas))
            {
                agent.Warp(hit.position);
            }
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Cash"))
        {
            if (itemCollecting != null) itemCollecting.CollectCash(other.gameObject);
            return;
        }

        if (((1 << other.gameObject.layer) & borderLayer) != 0)
        {
            isMoving = false;
            moveDirection = Vector3.zero;
            if (agent != null && agent.isOnNavMesh)
            {
                agent.velocity = Vector3.zero;
                agent.ResetPath();
            }
            return;
        }

        if (other.TryGetComponent(out Item itemComp))
        {
            if (!itemComp.isCollected && other.gameObject.activeSelf)
            {
                if (itemCollecting != null) itemCollecting.CollectItem(other.gameObject, itemComp);
            }
            return;
        }

        if (other.TryGetComponent(out IInteractableArea interactable) || (interactable = other.GetComponentInParent<IInteractableArea>()) != null)
        {
            if (!interactables.Contains(interactable))
            {
                interactables.Add(interactable);
                if (itemCollecting != null) interactable.OnPlayerEnter(itemCollecting);
            }
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Cash") || other.TryGetComponent(out Item _)) return;

        if (other.TryGetComponent(out IInteractableArea interactable) || (interactable = other.GetComponentInParent<IInteractableArea>()) != null)
        {
            if (interactables.Contains(interactable))
            {
                if (itemCollecting != null) interactable.OnPlayerExit(itemCollecting);
                interactables.Remove(interactable);
            }
        }
    }

    private void Update()
    {
        if (GameManager.Instance != null && !GameManager.Instance.isGameActive)
        {
            isMoving = false;
            moveDirection = Vector3.zero;
            UpdateAnimation();
            if (agent != null && agent.isOnNavMesh)
            {
                agent.isStopped = true;
                agent.velocity = Vector3.zero;
            }
            return;
        }
        else if (agent != null && agent.isOnNavMesh && agent.isStopped)
        {
            agent.isStopped = false;
        }

        GetInput();
        MoveAndRotate();
        UpdateAnimation();

        if (itemCollecting != null)
        {
            for (int i = interactables.Count - 1; i >= 0; i--)
            {
                interactables[i].ProcessInteraction(Time.deltaTime, itemCollecting);
            }
        }
    }

    private void GetInput()
    {
        // Keyboard (WASD / arrow keys) for players on a computer. The camera looks straight down
        // the +Z axis, so screen up is world forward.
        Vector2 keys = KeyboardMove();
        if (keys.sqrMagnitude > 0.01f && !Input.GetMouseButton(0))
        {
            isMoving = true;
            usingKeys = true;
            moveDirection = new Vector3(keys.x, 0f, keys.y).normalized;
            return;
        }
        if (usingKeys)
        {
            usingKeys = false;
            isMoving = false;
            moveDirection = Vector3.zero;
        }

        if (Input.GetMouseButtonDown(0))
        {
            // A tap on a HUD button should press the button, not walk the farmer.
            inputStartedOnUi = IsPointerOverUi();
            startInputPos = Input.mousePosition;
            isMoving = !inputStartedOnUi;
        }
        else if (inputStartedOnUi)
        {
            if (!Input.GetMouseButton(0)) inputStartedOnUi = false;
            moveDirection = Vector3.zero;
        }
        else if (Input.GetMouseButton(0))
        {
            currentInputPos = Input.mousePosition;
            Vector2 delta = currentInputPos - startInputPos;

            if (delta.sqrMagnitude < (deadzoneThreshold * deadzoneThreshold))
            {
                moveDirection = Vector3.zero;
            }
            else
            {
                Vector2 normalizedDelta = delta.normalized;
                moveDirection = new Vector3(normalizedDelta.x, 0f, normalizedDelta.y);
            }
        }
        else if (Input.GetMouseButtonUp(0))
        {
            isMoving = false;
            moveDirection = Vector3.zero;
        }
    }

    private bool usingKeys;

    private static Vector2 KeyboardMove()
    {
        // Typing a farm name must not walk the farmer.
        EventSystem es = EventSystem.current;
        if (es != null && es.currentSelectedGameObject != null && es.currentSelectedGameObject.GetComponent<TMPro.TMP_InputField>() != null) return Vector2.zero;
        float x = 0f, y = 0f;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) x -= 1f;
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) x += 1f;
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) y -= 1f;
        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) y += 1f;
        return new Vector2(x, y);
    }

    private static bool IsPointerOverUi()
    {
        EventSystem es = EventSystem.current;
        if (es == null) return false;
        if (Input.touchCount > 0) return es.IsPointerOverGameObject(Input.GetTouch(0).fingerId);
        return es.IsPointerOverGameObject();
    }

    private void OnDisable()
    {
        usingKeys = false;
        isMoving = false;
        inputStartedOnUi = false;
        moveDirection = Vector3.zero;
    }

    private void MoveAndRotate()
    {
        if (agent == null || !agent.isActiveAndEnabled || !agent.isOnNavMesh) return;

        if (!isMoving || moveDirection.sqrMagnitude < 0.001f)
        {
            agent.velocity = Vector3.zero;
            return;
        }

        Vector3 desiredVelocity = moveDirection * moveSpeed;

        if (Physics.SphereCast(transform.position + (Vector3.up * 0.5f), 0.3f, moveDirection, out RaycastHit hit, 0.5f, borderLayer))
        {
            desiredVelocity = Vector3.ProjectOnPlane(desiredVelocity, hit.normal);

            if (desiredVelocity.sqrMagnitude > 0.001f)
            {
                Quaternion slideRotation = Quaternion.LookRotation(desiredVelocity.normalized);
                transform.rotation = Quaternion.Slerp(transform.rotation, slideRotation, rotationSpeed * Time.deltaTime);
            }
        }
        else
        {
            Quaternion targetRotation = Quaternion.LookRotation(moveDirection);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * Time.deltaTime);
        }

        agent.velocity = desiredVelocity;
    }

    private void UpdateAnimation()
    {
        if (animator == null) return;

        if (isMoving && moveDirection.sqrMagnitude >= 0.001f)
        {
            animator.SetBool("IsMoving", true);
        }
        else
        {
            animator.SetBool("IsMoving", false);
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position + offset, detectionRadius);
    }
}
