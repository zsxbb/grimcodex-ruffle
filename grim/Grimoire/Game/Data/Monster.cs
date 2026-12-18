using Grimoire.Tools;
using Newtonsoft.Json;

namespace Grimoire.Game.Data
{
    public class Monster
    {
        private string _name;

        [JsonProperty("sRace")]
        public string Race
        {
            get;
            set;
        }

        [JsonProperty("strMonName")]
        public string Name
        {
            get
            {
                return _name;
            }
            set
            {
                _name = value?.Trim();
            }
        }

        [JsonProperty("Cell")]
        public string cell
        {
            get;
            set;
        }

        [JsonProperty("MonID")]
        [JsonConverter(typeof(LenientIntConverter))]
        public int Id
        {
            get;
            set;
        }

        [JsonProperty("MonMapID")]
        [JsonConverter(typeof(LenientIntConverter))]
        public int MonMapID
        {
            get;
            set;
        }

        [JsonProperty("iLvl")]
        [JsonConverter(typeof(LenientIntConverter))]
        public int Level
        {
            get;
            set;
        }

        [JsonProperty("intState")]
        [JsonConverter(typeof(LenientIntConverter))]
        public int State
        {
            get;
            set;
        }

        [JsonProperty("intHP")]
        [JsonConverter(typeof(LenientIntConverter))]
        public int Health
        {
            get;
            set;
        }

        [JsonProperty("intHPMax")]
        [JsonConverter(typeof(LenientIntConverter))]
        public int MaxHealth
        {
            get;
            set;
        }
        [JsonIgnore]
        public bool IsAlive => Health > 0;
    }
}