using TMPro;
using UnityEngine;
using UnityEngine.UI;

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

    public PatientData Data => patientData;

    private void Awake()
    {
        RefreshUI();
    }

    private void OnValidate()
    {
        RefreshUI();
    }

    public void SetPatientData(PatientData newData)
    {
        patientData = newData;
        RefreshUI();
    }

    public void RefreshUI()
    {
        if (patientData == null) return;

        if (photoImage != null) photoImage.sprite = patientData.photo;
        if (nameText != null) nameText.text = patientData.fullName;
        if (ageText != null) ageText.text = $"{patientData.age} лет";
        if (complaintsText != null) complaintsText.text = $"Жалобы: {patientData.complaints}";
        if (diagnosisText != null) diagnosisText.text = $"Диагноз: {patientData.diagnosis}";
        if (vitalsText != null) vitalsText.text = $"Показатели: {patientData.vitals}";
    }
}