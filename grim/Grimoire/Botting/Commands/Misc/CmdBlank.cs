using Newtonsoft.Json;
using System.Drawing;
using System.Threading.Tasks;

namespace Grimoire.Botting.Commands.Misc
{
    public class CmdBlank : IBotCommand
    {
        public Task Execute(IBotEngine instance) => Task.CompletedTask;

        public override string ToString()
        {
            return "";
        }
    }

    public class CmdBlank2 : IBotCommand
    {
        public Task Execute(IBotEngine instance) => Task.CompletedTask;

        public string Text
        {
            get;
            set;
        }

        public override string ToString()
        {
            return $"{Text}";
        }
    }

    public class CmdBlank3 : IBotCommand
    {
        public Task Execute(IBotEngine instance) => Task.CompletedTask;

        public string Text
        {
            get;
            set;
        }

        public int Alpha
        {
            get;
            set;
        }

        public int R
        {
            get;
            set;
        }

        public int G
        {
            get;
            set;
        }

        public int B
        {
            get;
            set;
        }

        public bool AlignLeft
        {
            get;
            set;
        }

        public string DisabledCommandJson
        {
            get;
            set;
        }

        [JsonIgnore]
        public bool IsDisabledCommand => !string.IsNullOrEmpty(DisabledCommandJson);

        public Color Argb()
        {
            int a = Alpha < 0 ? 0 : (Alpha > 255 ? 255 : Alpha);
            int r = R < 0 ? 0 : (R > 255 ? 255 : R);
            int g = G < 0 ? 0 : (G > 255 ? 255 : G);
            int b = B < 0 ? 0 : (B > 255 ? 255 : B);
            return Color.FromArgb(a, r, g, b);
        }

        public override string ToString()
        {
            return $"{Text}";
        }
    }
}