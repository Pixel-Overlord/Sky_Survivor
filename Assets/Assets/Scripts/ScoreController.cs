using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class ScoreController : MonoBehaviour
{
    [SerializeField] private PlaneController planeController;
    [SerializeField] private BuildingSpawner buildingSpawner;
    [SerializeField] private Text scoreText;

    private bool canPlay = true;

    private int score = 0;
    private int shownScore = -1;

    public int Score => score;

    /// <summary>Adds a bonus. It shows up with the next score update.</summary>
    public void AddPoints(int points) => score += points;

    private static bool InCave => CaveDirector.Instance != null && CaveDirector.Instance.InCave;

    // Start is called before the first frame update
    void Start()
    {
        score = 0;
    }

    private void Update()
    {
        if (GameManager.Instance.IsGameOver)
            return;

        // The height limit belongs to the city; caves can climb above it.
        if (!InCave && planeController.planeGetter.position.y > 50f)
        {
            canPlay = false;
        }
        else
        {
            canPlay = true;
        }
    }

    private void FixedUpdate()
    {
        if (GameManager.Instance.IsGameOver || GameManager.Instance.IsChapterComplete || !GameManager.Instance.HasStarted)
            return;

        scoreUpdate();
    }

    private void scoreUpdate()
    {
        if (canPlay)
        {
            // Boosting is riskier, so it pays double.
            int points = planeController.IsBoosting ? 2 : 1;
            score += InCave ? points * CaveDirector.Instance.ScoreMultiplier : points;
        }
        else
        {
            score -= 1;
        }

        if (score != shownScore)
        {
            shownScore = score;
            scoreText.text = "Score : " + score;
        }
    }
}
