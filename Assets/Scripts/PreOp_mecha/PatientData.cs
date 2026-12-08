using System;
using System.Collections.Generic;
using UnityEngine;

[Serializable]
public class QuizQuestion
{
    [TextArea] public string questionText;
    public List<string> answers = new List<string>();
    public int correctIndex; // индекс правильного ответа (0, 1, ...)
}

[CreateAssetMenu(fileName = "Patient_01", menuName = "SurgeryVR/Patient Data")]
public class PatientData : ScriptableObject
{
    [Header("Карточка пациента")]
    public Sprite photo;
    public string fullName;
    public int age;
    [TextArea(2, 4)] public string complaints;
    public string diagnosis;
    [TextArea(2, 4)] public string vitals; // например: "АД 120/80, ЧСС 78, SpO2 98%"

    [Header("Протокол операции на доске")]
    public List<string> operationSteps = new List<string>
    {
        "Помыть руки",
        "Продезинфицировать инструменты",
        "Продезинфицировать место разреза",
        "Сделать разрез",
        "Выполнить вмешательство",
        "При кровотечении прижать тампоном",
        "Наложить шов"
    };

    [Header("Параметры сценария в операционной")]
    public bool needsOrganFromFridge;
    public bool hasBleedingRisk;
    public bool hasVitalsDrop;

    [Header("Тест перед дверью")]
    public List<QuizQuestion> quizQuestions = new List<QuizQuestion>();

    [Header("Итоговый отчёт после операции")]
    [TextArea(2, 4)] public string successSummary;
}