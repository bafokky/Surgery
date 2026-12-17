using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.Interaction.Toolkit.Interactables;

public class PatientCard : MonoBehaviour
{
    [SerializeField] private PatientData patientData;

    [Header("UI на карточке")]
    [SerializeField] private Image photoImage;
    [SerializeField] private TMP_Text nameText;
    [SerializeField] private TMP_Text ageText;
    [SerializeField] private TMP_Text complaintsText;
    [SerializeField] private TMP_Text diagnosisText;
    [SerializeField] private TMP_Text vitalsText;

    [Header("Ограничение комнаты")]
    [SerializeField] private Vector3 roomMinBounds = new Vector3(-15.80f, 0.23f, 20.38f);
    [SerializeField] private Vector3 roomMaxBounds = new Vector3(-6.10f, 3.10f, 26.20f);

    public PatientData Data => patientData;

    private Rigidbody rb;
    private XRGrabInteractable grabInteractable;
    private Vector3 startPosition;
    private Quaternion startRotation;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
        grabInteractable = GetComponent<XRGrabInteractable>();
        startPosition = transform.position;
        startRotation = transform.rotation;

        if (rb != null)
            rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

        if (grabInteractable != null)
            grabInteractable.throwOnDetach = false;

        RefreshUI();
    }

    private void Start()
    {
        RefreshUI();
    }

    private void OnValidate()
    {
        RefreshUI();
    }

    private void FixedUpdate()
    {
        if (rb == null) return;
        if (grabInteractable != null && grabInteractable.isSelected) return;

        Vector3 pos = transform.position;
        bool fellBelowFloor = pos.y < roomMinBounds.y;
        bool outOfRoom =
            pos.x < roomMinBounds.x || pos.x > roomMaxBounds.x ||
            pos.y > roomMaxBounds.y ||
            pos.z < roomMinBounds.z || pos.z > roomMaxBounds.z;

        if (!fellBelowFloor && !outOfRoom) return;

        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;

        if (fellBelowFloor)
        {
            transform.SetPositionAndRotation(startPosition, startRotation);
        }
        else
        {
            Vector3 clamped = new Vector3(
                Mathf.Clamp(pos.x, roomMinBounds.x, roomMaxBounds.x),
                Mathf.Clamp(pos.y, roomMinBounds.y, roomMaxBounds.y),
                Mathf.Clamp(pos.z, roomMinBounds.z, roomMaxBounds.z)
            );
            transform.position = clamped;
        }
    }

    public void SetPatientData(PatientData newData)
    {
        patientData = newData;
        RefreshUI();
    }

    public void RefreshUI()
    {
        if (patientData == null) return;

        bool isCured = Application.isPlaying && SurgeryUpgrade.FlowState.IsCured(patientData);

        if (photoImage != null) photoImage.sprite = patientData.photo;
        if (nameText != null) nameText.text = patientData.fullName;
        if (ageText != null) ageText.text = $"{patientData.age} лет";
        if (complaintsText != null) complaintsText.text = $"Жалобы: {patientData.complaints}";
        if (diagnosisText != null)
        {
            diagnosisText.text = isCured
                ? $"Диагноз: {patientData.diagnosis}\n<color=#1B8A3E><b>Статус: ВЫЛЕЧЕН</b></color>"
                : $"Диагноз: {patientData.diagnosis}";
        }
        if (vitalsText != null) vitalsText.text = $"Показатели: {patientData.vitals}";
    }
}
