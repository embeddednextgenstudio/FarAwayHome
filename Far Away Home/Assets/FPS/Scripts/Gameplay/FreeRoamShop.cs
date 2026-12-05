using Unity.FPS.Game;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;

namespace FarAwayHome.Gameplay
{
    public sealed class FreeRoamShop : MonoBehaviour
    {
        public enum Kind { Work, Food, Clothes, Solar, Cook }
        public Kind Station;
        public PlayerCharacterController Player;
        float workTime, workReady, statusUntil;
        string status;
        bool allyClothes;

        void Start()
        {
            if (Station == Kind.Cook) gameObject.AddComponent<HomeFoodStation>().Shop = this;
        }

        bool Near => Player && Player.isActiveAndEnabled &&
            (Player.transform.position-transform.position).sqrMagnitude<=11f;

        void Update()
        {
            if(!Near||PhotoMode.CapturesInput||PlayerCompanionActivities.IsActive||
                LeisureVenue.IsActive||HomeArcade.IsActive||!Player.GetComponent<PlayerInputHandler>().CanProcessInput())
            {workTime=0f;return;}
            var economy=FreeRoamEconomy.Instance;
            if(!economy)return;
            var k=Keyboard.current;var pad=Gamepad.current;
            bool pressed=(k!=null&&k.eKey.wasPressedThisFrame)||(pad!=null&&pad.buttonWest.wasPressedThisFrame);
            if(Station==Kind.Work)
            {
                bool held=(k!=null&&k.eKey.isPressed)||(pad!=null&&pad.buttonWest.isPressed);
                if(!held||Time.time<workReady){workTime=0f;return;}
                workTime+=Time.deltaTime;
                if(workTime<5f)return;
                economy.FinishJob();
                workReady=Time.time+18f;
                workTime=0f;
                Show("Maintenance complete · +35 credits");
            }
            else if (Station == Kind.Food)
            {
                if ((k != null && k.rKey.wasPressedThisFrame) || (pad != null && pad.buttonNorth.wasPressedThisFrame))
                    Show(!economy.CanAddToBackpack(FreeRoamEconomy.Milk) ? FreeRoamEconomy.FoodLimitMessage :
                        economy.BuyMilk() ? "Baby milk added to backpack." : "Baby milk costs 5 credits.");
                else if (pressed)
                    Show(economy.BuyMeal(Player.GetComponent<Health>()) ? "Meal eaten · restored hunger and health" : "A meal costs 12 credits.");
            }
            else if(Station==Kind.Clothes)
            {
                if((k!=null&&k.rKey.wasPressedThisFrame)||(pad!=null&&pad.buttonNorth.wasPressedThisFrame))allyClothes=!allyClothes;
                if(!pressed)return;
                if(!allyClothes)
                    Show(economy.BuyPlayerJacket()?"Player outfit equipped":"A jacket costs 38 credits.");
                else
                {
                    var ally=CompanionBedSleep.CommandOwner;
                    if(!ally)ally=FindAnyObjectByType<CompanionBedSleep>();
                    Show(economy.BuyAllyClothes(ally)?"Ally outfit equipped":"Clothes cost 30 credits and require an available ally.");
                }
            }
        }

        void Show(string text){status=text;statusUntil=Time.unscaledTime+3.5f;}

        void OnGUI()
        {
            if(Station==Kind.Cook||HomeFoodStation.CapturesInput||!Near||PhotoMode.IsActive||LeisureVenue.IsActive||HomeArcade.IsActive)return;
            var economy=FreeRoamEconomy.Instance;
            if(!economy)return;
            var data=economy.Data;
            string action=Station switch
            {
                Kind.Work=>Time.time<workReady?"Maintenance terminal cooling down":
                    $"Hold E / X · Service the terminal ({Mathf.RoundToInt(workTime/5f*100f)}%) · 35 credits",
                Kind.Cook=>"E / X · Cook a meal · 6 credits for ingredients",
                Kind.Food=>"E / X · Meal (12 credits)   R / Y · Buy baby milk (5 credits)",
                Kind.Clothes=>allyClothes?"E / X · Ally clothes (30) · R / Y · Switch to player":
                    "E / X · Player jacket (38) · R / Y · Switch to ally",
                _=>$"Home solar · {economy.OutputKw:0.0} kW output · {data.solar:0.00}/5 kWh battery"
            };
            if(Time.unscaledTime<statusUntil)action=status;
            GUI.Box(new Rect((Screen.width-550f)*.5f,Screen.height-158f,550f,48f),
                action+$"\n{data.credits} credits · Hunger {data.hunger:0}%");
        }
    }
}
