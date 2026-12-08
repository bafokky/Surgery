using System;
using UnityEngine;

public class SurgerySession : MonoBehaviour
{
    public static SurgerySession Instance { get; private set; }

    public PatientData SelectedPatient { get; private set; }
    public bool HasSelectedPatient => SelectedPatient != null;

    public event Action<PatientData> OnPatientChanged;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    public void SelectPatient(PatientData patient)
    {
        SelectedPatient = patient;
        OnPatientChanged?.Invoke(SelectedPatient);
    }

    public void ClearPatient()
    {
        SelectedPatient = null;
        OnPatientChanged?.Invoke(null);
    }
}