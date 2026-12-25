using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class ScoreController : MonoBehaviour
{
    [SerializeField] private PlaneController planeController;
    [SerializeField] private BuildingSpawner buildingSpawner;
    [SerializeField] private Text scoreText;

    private bool canPlay;

    private int score = 0;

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
        if (GameManager.Instance.IsGameOver)
            return;

        scoreUpdate();
    }

    private void scoreUpdate()
    {
        if (canPlay)
        {
            score += InCave ? CaveDirector.Instance.ScoreMultiplier : 1;
        }
        else
        {
            score -= 1;
        }

        scoreText.text = "Score : " + score;
    }
}
