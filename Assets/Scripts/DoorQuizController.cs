using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class DoorQuizController : MonoBehaviour
{
    [Header("Панель теста")]
    [SerializeField] private GameObject quizPanel;
    [SerializeField] private TMP_Text statusHintText;
    [SerializeField] private TMP_Text questionText;

    [Header("Кнопки вариантов ответа (3 штуки)")]
    [SerializeField] private List<Button> answerButtons = new List<Button>();
    [SerializeField] private List<TMP_Text> answerLabels = new List<TMP_Text>();

    [Header("Настройки прохождения")]
    [SerializeField] private string operatingRoomSceneName = "Loc2_OperatingRoom";
    [SerializeField] private int passingScore = 2; // сколько правильных ответов нужно для входа
    [SerializeField] private float delayBeforeNextQuestion = 1.0f;

    [Header("Цвета кнопок")]
    [SerializeField] private Color defaultColor = Color.white;
    [SerializeField] private Color correctColor = new Color(0.3f, 0.85f, 0.35f);
    [SerializeField] private Color wrongColor = new Color(0.9f, 0.3f, 0.3f);

    private List<QuizQuestion> currentQuestions;
    private int currentQuestionIndex;
    private int score;
    private bool isAnswering;

    private void Start()
    {
        if (quizPanel != null) quizPanel.SetActive(false);

        for (int i = 0; i < answerButtons.Count; i++)
        {
            int index = i;
            answerButtons[i].onClick.AddListener(() => OnAnswerClicked(index));
        }
    }

    // Вызывай этот метод при нажатии на дверь (из XR Simple Interactable -> Select Entered)
    public void OpenQuizFromDoor()
    {
        if (SurgerySession.Instance == null || !SurgerySession.Instance.HasSelectedPatient)
        {
            if (quizPanel != null) quizPanel.SetActive(true);
            if (questionText != null) questionText.text = "Сначала выберите карточку пациента на магнитной доске!";
            HideAllButtons();
            return;
        }

        currentQuestions = SurgerySession.Instance.SelectedPatient.quizQuestions;
        if (currentQuestions == null || currentQuestions.Count == 0)
        {
            // Если у пациента не заданы вопросы, пропускаем сразу в операционную
            SceneManager.LoadScene(operatingRoomSceneName);
            return;
        }

        currentQuestionIndex = 0;
        score = 0;
        isAnswering = false;

        if (quizPanel != null) quizPanel.SetActive(true);
        ShowCurrentQuestion();
    }

    private void ShowCurrentQuestion()
    {
        QuizQuestion q = currentQuestions[currentQuestionIndex];

        if (statusHintText != null)
            statusHintText.text = $"Вопрос {currentQuestionIndex + 1} из {currentQuestions.Count}";

        if (questionText != null)
            questionText.text = q.questionText;

        for (int i = 0; i < answerButtons.Count; i++)
        {
            if (i < q.answers.Count)
            {
                answerButtons[i].gameObject.SetActive(true);
                answerButtons[i].interactable = true;
                answerButtons[i].image.color = defaultColor;
                answerLabels[i].text = q.answers[i];
            }
            else
            {
                answerButtons[i].gameObject.SetActive(false);
            }
        }
    }

    private void OnAnswerClicked(int chosenIndex)
    {
        if (isAnswering) return;
        isAnswering = true;

        QuizQuestion q = currentQuestions[currentQuestionIndex];
        bool isCorrect = chosenIndex == q.correctIndex;

        for (int i = 0; i < answerButtons.Count; i++)
            answerButtons[i].interactable = false;

        if (isCorrect)
        {
            score++;
            answerButtons[chosenIndex].image.color = correctColor;
        }
        else
        {
            answerButtons[chosenIndex].image.color = wrongColor;
            if (q.correctIndex >= 0 && q.correctIndex < answerButtons.Count)
                answerButtons[q.correctIndex].image.color = correctColor;
        }

        StartCoroutine(ProceedAfterDelay());
    }

    private IEnumerator ProceedAfterDelay()
    {
        yield return new WaitForSeconds(delayBeforeNextQuestion);

        currentQuestionIndex++;
        if (currentQuestionIndex < currentQuestions.Count)
        {
            isAnswering = false;
            ShowCurrentQuestion();
        }
        else
        {
            FinishQuiz();
        }
    }

    private void FinishQuiz()
    {
        HideAllButtons();

        if (score >= passingScore)
        {
            if (statusHintText != null) statusHintText.text = "Допуск получен";
            if (questionText != null) questionText.text = $"Тест пройден ({score}/{currentQuestions.Count}). Переход в операционную...";
            StartCoroutine(LoadOperatingRoomDelayed());
        }
        else
        {
            if (statusHintText != null) statusHintText.text = "Недостаточно баллов";
            if (questionText != null) questionText.text = $"Результат: {score}/{currentQuestions.Count}. Изучите протокол на доске и нажмите на дверь снова.";
            isAnswering = false;
        }
    }

    private IEnumerator LoadOperatingRoomDelayed()
    {
        yield return new WaitForSeconds(1.2f);
        SceneManager.LoadScene(operatingRoomSceneName);
    }

    private void HideAllButtons()
    {
        for (int i = 0; i < answerButtons.Count; i++)
            answerButtons[i].gameObject.SetActive(false);
    }
}