using UnityEngine;
using UnityEngine.EventSystems;

public class PegLauncher : MonoBehaviour
{
    // Kept so TargettingManager still compiles. Aiming no longer depends on it.
    public Vector3 mousePos;

    [SerializeField] float minAngle;
    [SerializeField] float maxAngle;
    [SerializeField] float snapAngle;
    [SerializeField] private GameObject ballPrefab;
    [SerializeField] private GameObject otherBallPrefab;
    [SerializeField] private GameObject cloneBallPrefab;
    [SerializeField] private GameObject bombBallPrefab;
    [SerializeField] private Transform spawnPoint;
    [Tooltip("Initial ball speed in units/second. The enemy uses 12, use the same for symmetry.")]
    [SerializeField] private float launchSpeed = 12f;
    [SerializeField] private AudioClip audioClip;
    [SerializeField] private AudioSource audioSource;
    public bool IsPlayerTurn => isTurn;

    // Read by the aim preview so it simulates exactly the same shot
    public Vector2 AimDirection => aimDirection;
    public float LaunchSpeed => launchSpeed;
    public GameObject CurrentBall => currentBall != null ? currentBall : ballPrefab;

    //temporal hasta que mejore los turnos
    [SerializeField] private bool isTurn;
    [SerializeField] private bool outOfArea;
    [SerializeField] private ShotEventChannel _shoot;

    private GameObject currentBall;
    [SerializeField] private TurnManager manager;

    private Camera cam;
    private Vector2 aimDirection = Vector2.right;

    Ray ray;
    RaycastHit hit;
    [SerializeField] private LayerMask outArea;

    private void Start()
    {
        isTurn = true;
        currentBall = ballPrefab;
        cam = Camera.main;
    }

    void Update()
    {
        if (cam == null) cam = Camera.main;
        ray = cam.ScreenPointToRay(Input.mousePosition);

        UpdateAim();

        if (Physics.Raycast(ray, out hit))
        {
            outOfArea = hit.collider.name == "OutOfArea";
        }

        if (Input.GetMouseButtonDown(0) && isTurn && !outOfArea
            && manager != null && manager.PlayerCanAct)
        {
            audioSource.PlayOneShot(audioClip, 1f);
            for (int i = 0; i < manager.maxBalls; i++)
            {
                var instance = Instantiate(currentBall, spawnPoint.transform.position, Quaternion.identity);

                var rb = instance.GetComponent<Rigidbody2D>();
                if (rb != null) rb.linearVelocity = aimDirection * launchSpeed;   // known speed, so the preview can match it
                else Debug.LogError($"Player prefab {currentBall.name} has no Rigidbody2D!");

                var glow = instance.GetComponent<BallComboGlow>();
                if (glow != null) glow.SetSide(true);
            }

            _shoot.Raise(this, 1);
            isTurn = false;
        }
    }

    private void UpdateAim()
    {
        float planeZ = spawnPoint != null ? spawnPoint.position.z : transform.position.z;
        Plane aimPlane = new Plane(Vector3.forward, new Vector3(0f, 0f, planeZ));

        if (!aimPlane.Raycast(ray, out float distance)) return;

        Vector3 world = ray.GetPoint(distance);
        mousePos = world;

        Vector2 toMouse = world - transform.position;
        if (toMouse.sqrMagnitude < 0.0001f) return;

        float angle = Mathf.Atan2(toMouse.y, toMouse.x) * Mathf.Rad2Deg;
        float clampedAngle = Mathf.Clamp(angle, minAngle, maxAngle);
        transform.rotation = Quaternion.Euler(0f, 0f, clampedAngle);

        float rad = clampedAngle * Mathf.Deg2Rad;
        aimDirection = new Vector2(Mathf.Cos(rad), Mathf.Sin(rad));
    }

    public void NewTurn(Component that)
    {
        isTurn = true;
    }

    public void ChangeBall(int i)
    {
        switch (i)
        {
            default: currentBall = ballPrefab; break;
            case 1: currentBall = otherBallPrefab; break;
            case 2: currentBall = cloneBallPrefab; break;
            case 3: currentBall = bombBallPrefab; break;
        }
    }
}