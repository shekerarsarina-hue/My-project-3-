using UnityEngine;
using TMPro;

public class GoalScore : MonoBehaviour
{
    public TMP_Text scoreText;
    
        private int score = 0;

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Football"))
        {
            score++;
            scoreText.text = "ГОЛЫ: " + score;
        }
    }

}
   