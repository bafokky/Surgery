using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public class MagneticBoardController : MonoBehaviour
{
    [Header("Слот для карточки на доске")]
    [SerializeField] private XRSocketInteractor cardSocket;

    [Header("UI на доске")]
    [SerializeField] private TMP_Text selectedPatientHeader;
    [SerializeField] private TMP_Text protocolStepsText;
    [SerializeField] private GameObject protocolPanel;

    private void OnEnable()
    {
        if (cardSocket != null)
        {
            cardSocket.recycleDelayTime = 0.2f;
            cardSocket.selectEntered.AddListener(OnCardPlaced);
            cardSocket.selectExited.AddListener(OnCardRemoved);
        }
    }

    private void OnDisable()
    {
        if (cardSocket != null)
        {
            cardSocket.selectEntered.RemoveListener(OnCardPlaced);
            cardSocket.selectExited.RemoveListener(OnCardRemoved);
        }
    }

    private void Start()
    {
        ShowEmptyState();
    }

    private void OnCardPlaced(SelectEnterEventArgs args)
    {
        var card = args.interactableObject.transform.GetComponentInParent<PatientCard>();
        if (card == null || card.Data == null) return;

        SurgerySession.Instance?.SelectPatient(card.Data);
        ShowProtocol(card.Data);
    }

    private void OnCardRemoved(SelectExitEventArgs args)
    {
        SurgerySession.Instance?.ClearPatient();
        ShowEmptyState();
    }

    private void ShowProtocol(PatientData patient)
    {
        if (protocolPanel != null) protocolPanel.SetActive(true);

        if (selectedPatientHeader != null)
        {
            bool isCured = SurgeryUpgrade.FlowState.IsCured(patient);
            selectedPatientHeader.text = isCured
                ? $"Оперируемый: {patient.fullName} ({patient.diagnosis}) — ВЫЛЕЧЕН"
                : $"Оперируемый: {patient.fullName} ({patient.diagnosis})";
        }

        if (protocolStepsText != null)
        {
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < patient.operationSteps.Count; i++)
            {
                sb.AppendLine($"{i + 1}. {patient.operationSteps[i]}");
            }
            protocolStepsText.text = sb.ToString();
        }
    }

    private void ShowEmptyState()
    {
        if (selectedPatientHeader != null)
            selectedPatientHeader.text = "Перенесите карточку пациента на доску";

        if (protocolStepsText != null)
            protocolStepsText.text = string.Empty;

        if (protocolPanel != null)
            protocolPanel.SetActive(false);
    }
}