using UnityEngine;
namespace FarAwayHome.Gameplay {public sealed class HomePoolPocket:MonoBehaviour {public HomePoolGame Game;void OnTriggerEnter(Collider other){var ball=other.GetComponent<HomePoolBall>();if(ball&&ball.Game==Game)Game.Pocket(ball.Id);}}}
