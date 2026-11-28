using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using System.Collections;

#if UNITY_EDITOR
using UnityEditor;
#endif

public class CameraMove : MonoBehaviour
{

    [Header("Camara")]
    public Camera _camera;
    public float _closeDistance = 2f;
    public float moveSpeed = 5f;

    [Header("Offset")]
    public float offsetX = 0f;
    public float offsetY = 0f;
    public float offsetZ = 0f;

    [Header("Focus")]
    [Tooltip("Empty object placed on the door. The camera approaches and looks at it. If empty, the object's own pivot is used.")]
    [SerializeField] private Transform focusPoint;

    [Header("SCENE")]
#if UNITY_EDITOR
    public SceneAsset toChrage;
#endif
    [Header("Keycode")]
    [SerializeField] KeyCode _keyCode;

    [SerializeField] public string sceneName;

    [Header("Configuracion de Transición")]
    [Tooltip("Asigna el Shader 'UI/DiamondTransition' o déjalo vacío para que lo busque por nombre")]
    [SerializeField] private Shader transitionShader;
    [SerializeField] private float transitionTime = 1.2f;
    [SerializeField] private float diamondSize = 15f;

    private Vector3 oriPosition;
    private Quaternion oriRotation;
    private Vector3 objPos;
    private Quaternion objRot;

    private bool isClose = false;
    private bool load = false;
    private bool isTransitioning = false;

    private Material _transitionMat;

#if UNITY_EDITOR
    void OnValidate()
    {
        if (toChrage != null)
        {
            sceneName = toChrage.name;
        }
        else
        {
            sceneName = "";
        }
    }
#endif

    void Start()
    {
        if (_camera == null)
        {
            _camera = Camera.main;
        }

        oriPosition = _camera.transform.position;
        oriRotation = _camera.transform.rotation;

        SetupTransitionCanvas();
    }

    void SetupTransitionCanvas()
    {
        if (transitionShader == null)
        {
            transitionShader = Shader.Find("UI/DiamondTransition");
        }

        if (transitionShader != null)
        {
            _transitionMat = new Material(transitionShader);
            _transitionMat.SetFloat("_Progress", 0f);
            _transitionMat.SetFloat("_GridSize", diamondSize);

            GameObject canvasObj = new GameObject("TransitionCanvas");
            Canvas canvas = canvasObj.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 999;
            canvasObj.AddComponent<CanvasScaler>();

            GameObject imageObj = new GameObject("TransitionImage");
            imageObj.transform.SetParent(canvasObj.transform, false);
            RawImage rawImage = imageObj.AddComponent<RawImage>();
            rawImage.material = _transitionMat;

            RectTransform rect = rawImage.rectTransform;
            rect.anchorMin = Vector2.zero;
            rect.anchorMax = Vector2.one;
            rect.sizeDelta = Vector2.zero;
        }
    }

    void OnMouseDown()
    {
        if (PhoneState.IsOpen) return;

        if (!isClose && !isTransitioning)
        {
            if (!CameraLock.TryAcquire(this)) return;   // shop or gacha is in use

            Vector3 focusPos = focusPoint != null ? focusPoint.position : transform.position;

            Vector3 moveTowardsCamera = (oriPosition - focusPos).normalized;
            objPos = focusPos + (moveTowardsCamera * _closeDistance) + new Vector3(offsetX, offsetY, offsetZ);
            objRot = Quaternion.LookRotation(focusPos - objPos);
            isClose = true;

            Invoke("SceneLoader", 0.2f);
        }
    }

    void SceneLoader()
    {
        load = true;
    }

    void Update()
    {
        // Someone else (shop / gacha) controls the camera -> do nothing
        if (CameraLock.Owner != null && !CameraLock.IsOwner(this)) return;

        if (isClose)
        {
            MoveCamera(objPos, objRot);

            if (!isTransitioning)
            {
                if (Input.GetKeyDown(_keyCode) || Input.GetMouseButtonDown(1))
                {
                    isClose = false;
                    load = false;
                    CancelInvoke("SceneLoader");
                }
                else if (Input.GetMouseButtonDown(0) && load && !PhoneState.IsOpen)
                {
                    LoadNextScene();
                }
            }
        }
        else
        {
            MoveCamera(oriPosition, oriRotation);

            // Back home and settled -> give the camera back
            if (CameraLock.IsOwner(this) &&
                (_camera.transform.position - oriPosition).sqrMagnitude < 0.0001f &&
                Quaternion.Angle(_camera.transform.rotation, oriRotation) < 0.5f)
            {
                _camera.transform.SetPositionAndRotation(oriPosition, oriRotation);
                CameraLock.Release(this);
            }
        }
    }

    void MoveCamera(Vector3 finalPosition, Quaternion finalRotation)
    {
        _camera.transform.position = Vector3.Lerp(_camera.transform.position, finalPosition, Time.deltaTime * moveSpeed);
        _camera.transform.rotation = Quaternion.Slerp(_camera.transform.rotation, finalRotation, Time.deltaTime * moveSpeed);
    }

    void LoadNextScene()
    {
        if (!string.IsNullOrEmpty(sceneName))
        {
            if (_transitionMat != null)
            {
                StartCoroutine(FadeAndLoad());
            }
            else
            {
                SceneManager.LoadScene(sceneName);
            }
        }
        else
        {
            Debug.LogError("JULIA ESTA A 42 KM!!! " + gameObject.name);
        }
    }

    private IEnumerator FadeAndLoad()
    {
        isTransitioning = true;
        float elapsed = 0f;

        while (elapsed < transitionTime)
        {
            elapsed += Time.deltaTime;
            float progress = Mathf.Clamp01(elapsed / transitionTime);
            _transitionMat.SetFloat("_Progress", progress);
            yield return null;
        }

        SceneManager.LoadScene(sceneName);
    }

    void OnDestroy()
    {
        CameraLock.Release(this);
    }
}