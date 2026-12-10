using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace Grimoire.Tools.CodexInterface
{
    internal static class CodexInterfacePayload
    {
        public const string DriverSwfKey = "grim_codex_interface_driver.swf";
        private const string LegacyDriverSwfKey = "grim_outfit_preview_driver.swf";

        // Compiled CodexInterfaceDriver.as (31903 bytes)
        private const string DriverSwfBase64 =
            "Q1dTD4IGAQB4nJy9CXxURbYHfG/drW93ls5CVBidjBODxiiLzqojhpCFkRAkIDrvxeSm+3bSQ6e7p7sTYN587yGKiIi44q6AuIE7uOK+Ky4kILgr7guLiuCG" +
            "5PufqttbEoLflx//W1Wn9qpTp86pqtbZktkqScP+I0knytKEApckSY8Xj9dlif6qI3579sRwwo4FLJ89IRbstmOSVzpWGvft+q1sxWOz73nrdvn5eb/IfXdu" +
            "MZb0fi4vuus14/PzbjSu/PpWduFlZX19fcZlKydc39Nn7P5svXHrzyv0J3dv1hY9crv8yP0r9L4vrjHe+abPOP9m/xvzrjBWbVqpP/Dy/z6y43P9rZculL96" +
            "d86e+TvkKzZcbdz78VPG+fdfKa+66At2x8KH1A8uetq45NrjUXxfvuQ/MrHiicTiKyuvubd17it9xisr+4x3132v33j+HcoFDz4oX3N/aMn1J955+wr9mfMu" +
            "Zuu+36HN/WCeceXHt7LrH5l98YoJD3/3uXzI8LlzrzSu+oHKa+Vdlz4Y98rL9Ld33PyvTn3wsPlfjbv6Kvp70XG/cNyHxlHkqQ++54RvG/c/xXfWbf33Wif8" +
            "47jj+N9X40S5PzjlbnPC6snCLTx5G6+mZ1yA/+0Z96+/ubfcGN3ulPfMuKP+e8lTu498eRx3/nvnOIr9m/t5J36TE7/Nac+OcSujVECyH96TRbk7nPYoJwu6" +
            "erII73La8zuH/o4TPsxp3wanP7ITliRR70qn/svG7TmSGvC5067Pxon+POnk2+qU952T/pxxvHt/+9Kh//5k0e5XnXY/4bTzoJNF/m+S4/u4SH+haMfos5z2" +
            "/PB/wv3aGbd3nfrvGbf131ThS049e53xSM6D5IzLYY5b7LjMGZdDnfp/57i/d8an3Akf4qQbJeiTRjv5f+OExzjxI5x2jnXiSwQ9/l9OObvHPb2bD6DT7q3j" +
            "aJSK7/x+XD3vwI/OuH03jjvFe5z5Ts7TX53yTzx5723f9Da0tTrjt9Hp53dOOulkMT8PjJsqBtwZr1fGXeIpHmzBG03TqupqWmY4br2rcfzfW06pOaPJFY3E" +
            "EjErmNATVqzdTujxmcFQKK76OqyE2mmHu9T2SMivWjHbYrOjbso2qWp8zaQm15RkxmkiY5PIWE0ZGyhjHTLmNljR0lGlU0LWHDsW10+fUjreikn65K7ONjum" +
            "NliJDiUYTiidwbDaxT3WbPeEoC8RjISt2BxPIGTFO47tSgRDcbMlEgu2TwjGo8I3zZ6dyGlJ4FsbCSeagu0eHphkh7k/FPFZoSnB7kjCnGr7Ela4PWS7RXHt" +
            "dqTT2yK6W9cRiScogbclGP4nXNvfFI0FE3Y8p4WPRG3M6rTj+S00HvURjOT4SFfYn9Pij1nt9VbYH7Ljakt3MK61RAKB0/n3DKUl7jNAC7aF7JzOSFfcrglb" +
            "8PtzeaC6Ixjyx+xwcSI2pyqRsHwdEzs7bX/QStihOd4WC73vtpuC1OJEJKzFE1a77bX8/ppuO5yYFIwn7LAd03goR/TIJn88r2rChJoJLdMaW/gk50XCVX6/" +
            "7Z8WaaISclt8gfZpHXan3QD+UGZEZhjjI5GQbYX1qIVOxouqKVDf5Rccc6wVLxvzu45EIvrXUaMsf6TNPtYX6RxV1XTcqLGjR/9xVFtXMJQIhg8SLfBjXjDH" +
            "f22IdAft6lAwWpxNF4Nalk2cINzGNhr4asyiFUTPfpudiDOyGBORcMQQhfwmczz+yoeI4q2Er8OOMXuM3hWZErMDzB6riwxmSzvmd2okksiJ2fFICAOfiMTs" +
            "opaW9liwMzkijbPQrsJs2njbSrjAQdOCnXZMb4kPkm2qbfnnyLYzSfE5mLnOgqpoNBT0WcThEyKd6LFWjeh4blavcrN6levrisWoKzy9WocW53ZY8Ql2IBgO" +
            "UkG5aEc6pMbQnTxfyAp2prjIBf7hfJcHdoolOEdMikSiOZj7VMmKHYup3ZGgvyhmd4LXsxguB8X765zB0kU2j0jHC2Z2DKvOiidoYBriBXzFTEK4is9dQ9xd" +
            "c/rEaS21U6saajyRcM3sYIKvLW1WJBbye8Jdncl14UZvuL8qUTI4i+RVR0KR2LSYFY4HIrFOM5H05fmyIuTZ8hxtVtCf6NA77GB7B6QbpIJ9unDO0KxQtMNi" +
            "GOCY7W/oAjtjauxYfnvMtsPpcF5bqMvOiOa50mETmRsDgbid8PCMwu+mTA6ZZxB+I4BVQ5LQFwmDCVhoNgvNMdFhLlbirnjYilKfaUYnpUSYhsnsjGoxSqM3" +
            "JWKYVa/fjidikTkTIIcmkXDVQ3a4PdHhaUkK9PHtuSn/VORIhyCC43mpUH102uxEOtiQHWyioDcVnNQ93vK323kZBMTnZxRGwjQ/o7TscBMPF6TTY4lM5etQ" +
            "yOPxJMa5j5qc9FODcxw/b25uKiCKd0JOYR7Oe7W27acxIP/EcLQrUR9MGC20pY1vN1poVxvfrrXMjo5vL+Z8W+3koRJOsecUpog8M1GHZaUTMzY9qEy2Josa" +
            "+VydnuE/w6RdqjZoh/zO3kNbVD4kDUmLKuwu4GhsLlQslwvYfYLtbp4J7GslNBv7pN/NvzytGsBXjQf/batt6IEeTFiQJgV+O2CBIdMZc8Fr6ZAa7Yp3qOGu" +
            "UMhEm0lQ2H5PIjIpMsuOVVtxW03Eumx5jBawQnFbHq0F4+iTXKlh7QUTWlUsZs1R/xkJhodlyzdnV3NBN/DTXuKhLcYhHpSdNLXxGOBuXyTmNygTWLk4O12V" +
            "zwe5wiOhI7ipQEHqV3VTF1dueI2O/+BBU1SFwMzpRAj2q3E8GmPHeE3C26+m+mhTYk7INmog5i0IKkro0PqlbIxavmBiDk/h+PuNArFOFQkDvhmnQiUDUzVY" +
            "s+tzkokoMHyQkroSkVrLb3tThTmEfrU2dURm1UenQMzxgUiG+pVIgmR6GGrTTNvPS8wkDB9YYlL96z/siBIK4SARQkUsGRhBrR+ETGrkIGRSLAchV4FrigeS" +
            "T48ekk2kheRwaT51NCNcMjDlZOxRria7PWKXTp+Yk0xP1BEDEzdhYU6wQwmrIJkwRRmk6PHoR6pEChw8SIkd0L1m5aWK48FhA9PB8SQTwT9IbTTGqdoocNDg" +
            "nY3nZnYy3k+nqY5PtbuF+tsOCQ1B6RZSkeiH9k+b2onj1fHuQigNcTuLVDKL1MI0iXRVSEZPULSQBIb8n5K4HQtCzP07Oy+z29wkJ6AVBEjjn2XFnVl0pwUs" +
            "6woyuyu3JUCqRjUkNjbfHAuidk4tpCHamMsDSVGcG58T9qW21JKuqB9K+SSoL1Myts6iNHlacnsalqY1ZZgNaerpUaTKS4epe4eI4ISUKTElEucaXFyHZRQL" +
            "zsa+b1sxiGNo62YIUpuLHbPNxtDXopZcTMOsqbQP0fZk2GE/UdmUiQU+jEzCrotZ/qBNvDU7J+mfNidq65MmTq6pmpoTIp3IDnNtqoCXmkxF5eik202L6FTx" +
            "tIiL10W7q9+KzXQyaYFQJBJTO634TA2sGbXVMC2XYBhaZthnG1AZ7dmNAdbWrnb6xtdpfBr0Ni5nZb/bh8ywtyCXjWjM7j4tGDfJ5UJRbtM7fbSjF3TaVrwr" +
            "Zov9tskK2O5OX3I+vGmvmAtPpy9l+ubAggsnowspINIkSblESqVm9VNYwxTWNMWAYsVXPVyumxc5LaDWVEXtWAL+HGiaIYxGA7oezwnGp4ep5/6qWIKyTYIF" +
            "EjJpsxfDFOPKZ1skkYh06sIWcic18qqEN4ahh5Ydm+iYoK72mBXtCPriBTTofO9M7mduolQHY+AMnfZFO+bMdSNsNmjKtOmbQWiXE2KRaNxDPmzN8cTpU9wp" +
            "f11OyjvVjqbTVE8xsUQTcybRqLeRlknDAAOyNobFUSJWStjXgaXlTy1FV+ecqm4LCpgLvGwha8CItP1zAvwaVnH9FBf/YgujYAMPNiSDTTzYRMG8lngnDIsO" +
            "aHRkGyWDDdnBJhE0qiFl4rB70sOD1aWUjiplpUeyI45SaeSpaD4PWEWRsF0ECdLuMEB1KBK3xyfCJW2JfizBY5Ro1WlGOOqjpWJ0YjlilMmdBvXe1RAJN1jR" +
            "iRP0KD/TgEVJZCUa7ix2GjktqZrylhOP0WJv4uYfZ0kuIdBgDwVoj4O/gPy0sdEuVhX2nx7NhRZmz0qKQRb25YR91VYYqhvRzLCvPkhSbo477KMERHSFfWTe" +
            "BmfrYR8xggFndmJ8HZI0QTgQiSVCLIEvdD67rV1ri4NutDWgHdZsdxv2yxgWUijkaUtXxWxujnBmnUgL2t3WBUYOU625XXGbZFd1Vyweibkb+GEHmY3uhsbp" +
            "TTUtExpnTC6OhFNq9BT0vBoa60xzauOkSS2Np9VMzc+IJiZ2iZjp0/IyI7q4SptuA7P/XdQG8VKdPJdxlA5fpBPJ7awKSWrBpOUrJ5PuyPeUQm/5ZvqxagrS" +
            "JkNtxIcO+fMzjAiqqzhAdGHYpkrUuNGRE4nCdoxDDU7E5mg8XQ4a3mSTsIBodzpF9VFnczOCXaSpOgFeDbMDWhvNBrNp53bs6Ul2uNBHO9lk7HI2n1SQnKzQ" +
            "/rj01C0fbUvkwHZWfOEEpCmxmtHpO30KYlydPqx9StLpI7Zz0Qkf2foqJSCL9HRhqs2yQjPBj3zn4XtkXpy8KcPGsPjqjyvRhmotSkLQzRNM4TuBs3riLBFk" +
            "iXYlMSfq5roD31+JqzJsnSra5b0kt4SWU8tNZedgxLGbixxhx88DavxB2tocVmsAM4GXiMjZsAFD6BJR06fkZkRMj5q8DcS/asgOJHJJ/s2m9BMis8IekWdG" +
            "fU3NpHweM6PDtkNNdGSAcF0sGOV+Squ0RWarUHmiWshqs0NqDK1ipaXyEckjG8GVKu2kOj/8O93L626iUxjemtMF/Yz+9DPy0oTGQOD07OAZB2PtR1PnhlMw" +
            "aFY7P1TS+NlGfjo1b6wnHZ6R4a/X/KSbKlZbvJ/uVpWtu+ktFil4Rf0TkTIIQeiznbngG5bjx3beZYXccc76pJhpXASbqTPC/H4HdAUDzvoOzT6THJUddLXY" +
            "QuEzWqJW2A7F3cIlNva0kGyno8+EndvSZoVnYgmiS76ZWN5gyq5Oyjl+Du1w3gwK13kd2z9FhFGe20LbZHUoXm2hqbktscisiSDw8vNbMOZhqlWofe6WYLhb" +
            "eHNTXoo2KTQ9iP0jNxSx/OKABwI7N25126mQyfVkMqhzwLU0JLyAfNJNsRN3Vse5kuwlEz/S3h5Kni7/Bnmh+XZAmR3PBXQc6xYFYrRnQbNFE6dEol1R2q7c" +
            "4OtEWAhi7uWCV/i6El6xyKbQWPIOFsRhR4kyp6FZiWDU0xH0247fpDmfEkI6L/mwHbTbMZE6v5NmdiI2vol8fLx0iChkoe0nclEwjgoDwYTTTupISYDLdUj6" +
            "8XO4/tXU1QadqjjqaMeZFRRzpaQaQh9sMzEciJA8KXaOcp0y67DF2bGDg/E6foB2mjiYHz+nyU4koOMMC8an2In+1GI63/aLewvRQjCBV2wY6YEZhgXPlbDJ" +
            "FjGtU2EhV9udgFCOTK6DNIUi1DhRdGZ0HrGDQ0FjCix+LQDfREeT9qYozonoMDqwpdPQrHKEjuaQeJeCoWBijjulQs8uQt5IVyIrVwGdOkPvSffLSz0Id0XB" +
            "SpwY9wbj6eVAE1cIsTaRrwhMEF8T/hGOSpxOGCd25cdHSd5Mx5ESFZiMrc72F8OImNkVTcdB8tuHJW0lZ1VlVE+rtYj4eWpkVnxiOHUsfBCtkOx0jZQmT/Dz" +
            "xHA371we3Q3x4BSIwHg+qREIUDGxSCieH4xPs9omkTyf0QFFvdBvJ9ArMcOImeifXcxPZ9uDWLAO34Ce56PllEpWwINCRwADY2V521NsBgL4LN83B+OcLsEb" +
            "gTXSPS0ShZ+vzRxOOLWGBwp4gJ/cw+qm3aeQU/gMJFdzQRaJVrU3m4LVLcrhTeJ5hDYhWJ2ns+PFjhqF+UdCR74URInlqIVWm5DtfL1TSXwtgruK7TDxWXLV" +
            "CnqBIIo+12Oq4wc53ODMSDzJCI59nJyofIcvk2HX+GmTW5om/qMmd0JNbdX0SdNapkycVl2fM2VqzWkTa2a01E1qnJE3oaapuqWhauopNVNbmk7NCk44NXfi" +
            "5NNaplWNb6k+o3pSTQ6F6qZWTWhpmHZ6xWDXpqNgqmGJ2KOyxPXQSbNk+VFDJs28cjp6yJTZtznlQ6ZNbR9jhkw22O3j0I3IvlAcOm32NdPQw5C5y1UOXWr2" +
            "FnjM0In77Y9/OcBc7H/zPMCEZ+6sIw/Q0+SiG3oKU3vyEb8iWVdi6HHov5sfO3Rv+m/1Rw6ZPEMPGLpLKSXBVeccbgzd6v6qxNCM0U/PGLro/krI6CFTD6Kh" +
            "HHfA4geqL0MvxsF0m6FzDKb4DJ1jMK3oDwfo+uAq09gD5BpEnxq6aYMpW0PPYX9NbOgmDaqmjTqAxO2vww3N3ykF70CTMFD7G1qSZquGQy/eAXrj0IPYX6kc" +
            "ehAH1TiHXgqDq6NDy8i0rjr0uhxEkR16cAZouQcQm/1U4KFT99ePh2augcrzn4duy/4161+1qw2qdg/NqIPp5Cf8iiW5P4V96MkcRJs//oCawCCq/gG0qCw7" +
            "4EDLLtNIGHr36WdBDJ24n3kxNKMMtD2GnrXBDJMDaZaZVsvQK2iASTP0muhv7ww9Lv2MoaGL7m8pHUjBTJtRQ/dwgI2VC7ctYsXE67uhJ2ugOfYrKsu01X5F" +
            "nzMMuV+ROsPKO8BuN8AEHJrPBrMPh+7sAOPxwOpfpmU5dHMGMzuHbs4Am3RocbMfg3XopZVtzQ7N/f1MXRaP5DR1WPS0TLxTFKfgYZu/OeTm5cF0EuujMlsi" +
            "XGdqiYq9UKWLOMM5Gj1ksFrpbefonKPL+FGrODUOhLriHQa9HESFOYFIzGdPtbnVaYaCjonqSj7vK3COgano6UGiFGZRst5LChJ/C5lN4k8GDs4i0W7ucFN2" +
            "Wn7SLHfLccUf6TTozWZ1KO6i5pLq4u2w4lmPFT01k6fB4OePDV0BUmGx73m4ByMMvxYlg00OsnhCiYZDLBjUgjT0Oj+u7TQjSS1U/qc8U+5k9mjNbsIeZdB9" +
            "M3Jq/KBZpwdSPlvzUeuMMDTw06yQ0pYIax10f5NL4zWV69koKV+cKQuFHRrCMEzkqVgHwUDQ9nPWpbNnz3grPNNRaoomTanlWykld2i5KVq4u+rUvGSIcmUE" +
            "mzoi0apTU/kb7Fg735irTjV9yf1V89vRRIcc1nxkqxi+EK+f2d35dLWQeaPQGZxtx0xSEJtoBDUuT/RgnCpV6QG1ERGXz3pHJITOmvQegD8H0DvpQrJbCfpn" +
            "mxiWKfzVaI4Y3HqeVrW6G6rNqO0EyTcJCq/wTYBKXRt2wVcTi9WGDYoMhme6uAoNA4YPMCXna4bu2RJQVMQZ/CwrnBDWi4u89Xaok3uq0SyDPFB7Pc6KIbU9" +
            "H2aLCMFaQVyuT0yV2O7y6Mk5mVn1/B1pLl0oCMUNM5uXDtFMqW2R2TPoU6/Y04Iat87yBTc75h0YpHrSxOpTnJsrugU1He/0ac6KyDI6+XWZalf5/aYYUdA0" +
            "Co5VErMT+Q6lFLLsr6WNk73Z4dpagyz0acGoiy4nZwQTHQoMUroWj9tyuxK1/Bp/NyvPkmN6mC7jQtrUxumTJ5gYrDi/+XP/PUI39fwlnK8rxt+FiIsa/tiA" +
            "v3KgdxORmfYM5putcV7S26qRK662TY+2qyGwn1u80+SPK/hcIJrPBRK4AlYo1Gb5ZrIgVmGcorRgHBFuGt1JXNk3gmTozk5o9CQlbgaCsTgxhO2O22iEn7xq" +
            "EJa9CqkeMvilT7Dd5di9fpVeKihoPXg2GlfAryr0L6ztaXKu7Fbs6jFgV6oX3rEYZ9QdAydqdIIFdkfS+EThjNe4o1IN7g66rRNhG9VqcXo24LHDHWR/dYLf" +
            "NZ7CnIX+lVI6N380w71KvKaJdQZZ1GZtFuuwmS/CrJg+w7aikbAe5wcHss/VFhUrx8MPZ1ApOIh3r9bqNmYFZwYRzqE4IQvAXtFgwteh++0QpezEUoHrcjZt" +
            "vx6wuhE2kVtslQbW5gwUw+wptEwn2CGonW74GsQpgeGsBRetgvpEZ8gVoNdT8Oi+rgSUUo+TgEieMLZGTBztfW6/Hfc1WZ3RkK1FY5E22xBvYM5QqWkuxAax" +
            "xdUnPWcweyq/WOAHOYGIeOo83tWBYul8w03vOsQKZHa1KcaH3gmfOKrtpBNH0dvYk7T4BNSp+uxgCJwTt0UPVOoMfWrlWrnBRDZBp07WCi8LRfNgndLpQMDG" +
            "aPtsl78xyp9judu5IMHsBtxtE5KnIqY/QrIHsoIEE0WabfVBvw1CnEX8zB9S7H/RTgH7QYtDxMQ9qLfeCvLXRfmOn+wquirPoTdvtIyImAo0zQyGPclAzZx0" +
            "qvHoWiowDfKiIBmg97LxeCQ2h9WPYfWjXcQXJP1Y9RhWPdqkYHUoYs1kdWNY3Wg2ZQybMlr+qxanhmhxkq/sr8eY4FghgbyzrDg9o8QwC4LeLniC+BfKsRlL" +
            "bnBYNtMUu6pb59M3gf3nP8zXURCzk2dbjlSiRQbNxu3I3obq8QW0J9HuzQU/TbyrurFhyqSaaTWuiY0tNVOnNk7NmdiIPQBjQNt8XlNN9fSpE6edIeIKm2ys" +
            "6mBiTjpFbleYzk34w4VINDfjdwpVYJ3j9AB/6MPs47V4g52wlHjMJ0cU9EyzoGLHDexKPrhYKTOpR2F7Vs2/otg7o3Nor4gbNJ3ofA5xWJMzwLnJAB/evGRI" +
            "MIsnGQR3mE7XsfYj3awjYNIhKjcz5Q4Xf54EZUB3XlUJp6HaDZmIYZsC0wTeBufRlUFNgsZmdIBrRjWMEm7tqKIBW0hDNbPreU319P5D6+CPP9q62qBs6cF2" +
            "iH0Mxx/0OH96wew/Gj7xCkODphFMqD5smy4Sz1SBSkuZh8ijz+LiyhROYyBg8qGPdUZi3Me7o4axl2s2MbeLiGkPbcw8GWpwk0dIP05rCMZ9Hns2tg6wH+ZD" +
            "CfljumATpSsW0uk3NGHbVdsV5o9rtEgYLKD4ErNzRSKyyCEyNLsWigKzJ3kwusTnU6xEB7NPU7vjswIKNB9mTyiw+v8wh9kzDIczFXvqWJUa5J4+ddJU+19d" +
            "Norr9KmktRvOjw9Y3MfaxqodUHTxCXWqfKRIOisQdswez+xa1jaLtXWwznbD4u/oTnfcM/RohCrW7VBwdjCmQSYHfXrcF4uEQiw008B+NxMTrwWDbVa7YsVi" +
            "LB5g4U7SVqtiMb4VwKWlHqXlY5AHBJ0T/EocuyB5afvUSTecOMFDqtNE53lm6Wy3D7xFunZVQjn22GPd/F3pLJK5/A1qWJ0NKa9bAZgRp5vYyCYE24MJTIcd" +
            "1qP8xRkYJOwvhMJZE+KbHldPUYQSI0CxTgRI6vFHiELVYzGfQc/3UEdeaoq7oHt25vm4I26nbL/cxbrGuvibRgw36zqO2yGUj3toPt0iBx0DYao6VWCsxk+F" +
            "8pJmRDhOQUwWHRhEVbhx2g9OpU+NC1sJbTbRAh8xq3h5JDS/HIsYmR+3hUIeHhBWY268K4q+x+PcfMyjpqRPL3KtTMvY6+MdEcd9ZGnni9EXxiQ9LOC2AUVP" +
            "ILs32G76HDs/ntuB4un5J9WZEaI410x7Dj+syEu+zxMPWuSx8vHycQyDFZvNsBEkRrPEWJY4XsVu4lfQdfYvW/FjAZ5ScwZ/oscSbUog1skSASXQmTDDyeMg" +
            "lSRVrt95ocMlK2klxAtx3iAWb9NoD44aIXHspEDac0toiuNSKcR3bn54BA3ZPzsfW0pVxqgqgYjPQFeI/9QEtCdt4uQp06flpt6YkUZVQMKzNBIOzSn1iRMK" +
            "Zoflf5MuU00LOO6COsPNVL2t5l9dwajWBkESUydHErZrKlTALpi07lNp5ZbSBmU22VBjY9PjtsqVdhI1Rg2WFthQr+rsggrkmmz7ZtLjJnW8HUqo9IskBeJb" +
            "JUmlktzSeC+0plmRmF+pmm276ixMLnLqE6x2KPoGPY2s6wprU4OBkK3Ap87oCEaV8ZFZagO9ep5CP8CMdWqYxEBAnYHUCkxZ/nB4Bv1szRV3rqlYYhZLdKhY" +
            "zLMN2klqOxMaX1BqoBpzAhEGfkia5cljEKh+wSAfLI1/FcyZWwgVetrHxow2heyiOQJXjKbPGPqMpc9x9DmezRrDZh3HZuPf8SzhY/GYG010DolcWDz8fRnf" +
            "EKlxosAzcpzjh4lhzK9JKj5/lqjZFHanwmMNv+B3Jd42Whe8rYATmK+N2aco9qk1zG5y14WSjwFHZSh6J7bFTjqRfKX0c6i/jRwzemQpN2P+NvL3tfxv5ElD" +
            "pD98zOjDnfSHO+kPP2nwY8TBiEUt/G2n8+qabvqC0UJBgw7oh8LNSfmCNCHY2TQHGqX/IPol1vRwEDtIVVfMSh12D3dO+PmD06yYeDGYgR7FpaJo2gvpWWY6" +
            "MWqKF9C9Y4pE+uHw5EQ1RNCiGJGpvTHoAF7nJxI8PWUvoongIfHKgJjdy6/bkyWiD8XiRCtF4gf7ObWN1dObWiZMbGipnpYrAo2ntUyuaqgZ+kxtP0Pxp19z" +
            "EzLIOB3ghHCQQRz6SHTgCA99ojhg+IfuyP7nZuiD0f4TN/S9yiCzeoBHE/2mfOhRHYwflEjbPxV/xKfAYNe6gqScdgX5rsf8MY94NU+J4x4hK7hftfDV6TN9" +
            "otHp4zQ3WWNVEDOJuEr9MCg6Pn2iip0kqsBmclnORGr8SEHH0HSFEswKu1ta4p0tFNuid/DVqE5unFyjNUycVjOVzR7N5oxmvjks/m8lRr8WwqA08aMLGPSx" +
            "GVqHFQrMcAXDYKo6C5pCJFqvwmw9gz71Gj0YnqHzH3ScLpwZKklk7Ked+vhgotOKuuKzbDuKjueKymsjMdrWmW+su40noF9HuALOy3R36kSOxDTYDEIyEZvj" +
            "wa5KD3P4YYnQmuIJV1JRcouS6UyPdQRZh08LhuNV9MNJ/hpXn2q318yOmmf+d/zo/wBlij2e7LO24oxTVT5tNGUljtzi4je9oLyZZKrJSSdOutLpDhLkSeLJ" +
            "rCDSWakj++iX3lxJKXBuVGuTpca9kXBtMgk/uhjuEFLlCJONXh0dIk7ss6N5KcPIqGlMdMB0pKMo51fkB/MfsNRmCGnndywHuuLq18YD3bJkd2DoNb//3v3x" +
            "V1xWDNL1oS/sBx2XoV987G/QPM6NAK3DnGhwth1CxgApJvHZLD6HRWezaIxF21m0jSzYKZRC4/89CiXRntBn0nroprVYFZ6j8csmR/WAzsDsf7jozIh4hvmC" +
            "zOenhJPtWS4y2v3TIlFPcheNJeY4XAWNjn6qF+w8zLmayR6d1A3N0FfWQ+flP0qbZIddvPOoKy/pEbXntPAbBfE8IL8leb0gDqDFj8r5ZQEfei4Bc6OpMKYi" +
            "xx/kneaJclqE+sMD9Ct+OKLDYvY5nSY9+TY3RSiMpJ+fNXTRSbj/YOd5DJHj42002xb3EENfQvWr6Ve9j0ilPtDdaP82Ds2I++uAMbWGfugxgT82tqL8xkzc" +
            "A8dT7xhz+bv8difHgV9W7KeYoV/9ZdWhT62ZPKFmqhKFwWGjAJXKc8M6t0JB6gdLjGGJ43LC/D8vIF4WaL6OmdN8Bn1RaV5LUAyQODfVhZiW/+BtEaZj6lVU" +
            "EWerVJDzWkkwPjEcpzMk5zqjqy2Bcc712/x5J79zjQ/9UGfwEoYegaziyQJ1XgbQsBTx62feuin0y0LnnXH/sR76/jS7SI1/h1Z3Bqn1QPfe/ZukxBPtql0b" +
            "6xxOSxzWCu18/d6yjBj4+iReG4n9ih1g/2UOzaZDVHiQJpeUlBxWckTJn7STDipxjTtYHi4PP3l41fDxw6uHTxheUzK1ZHrJ7XLJc0rJSk27TVNyZaYbLtPt" +
            "ycnNy/fmMpchfLLpLrnYZcjMkBVDVg0512AHGexggx1isOEGG2Gw3xjKoYb8W0MuNeTfGfLhhvx7Qy0z5HJDHmnIRxryUYZcYchHG3KlIR9jyMcabJTBRhts" +
            "jCGPNeTjDHa8wf5gaH802J8N+S+G/FeDnThCNlitweoNNtGQ/27IpxjKZENuNNipRkGTwaYZhacZbIbBzjDYPwz5vw3WbMhnGqzFYK0GswzWZsg+g/kNZhss" +
            "YMjthtxhsKAh/9NgIYN1GoVhQ40YLGqwfxksZrC4wRIG6zJYt8FmGWy2wf5tsP8x2H8M9v8Y7H8N9n8Gm4s2nQXMkw3X2XDPlQ15AXAesFA2u2VzlmzGZPMc" +
            "GZHny2ZcNueTdxHiL4C7GO6FwBLgIuBi4BLgUuAy4HJgKXAFcCVwFXA1cA1wLXAdcD1wA7AMWA6sAG4EVgI3ATcDt6CuW+HeBqySzdmyOUo258jmPDSmaLVs" +
            "dsnmaETdAdwJyl2yeTc18x7ZvJfce2VzDblrZHMtuWtl8z5y7wPuBx5A9x8E1sH/BNyn4D4N9xmU9xzwPPAS8DLwCvAa0ANsBDYDbwBvAe8A7wEfAB8C24Cd" +
            "wDfALmA38D3wI/Az8AuwD5gLXjwLOIcZbD7cc4EFwHkInw93EXABsBi4EFgCXARcDFwCXApcxgz1cmYuZTTczLySyeZVwNXANaCxa1HWdcwovB7uDUi/jJnL" +
            "EbcCuBFYSfluQtzNwC1Idyvc25jhWs0M427gHuBeYA2wFvnvBx4G1gGPAE8BTwPPIN9zwPPACyjnRbgvgb4e7stwX2Hmq1TXBvi3AG8AHwIfAR8DnyLdl8A2" +
            "+LcD3wM/AD8CPwE/A3sRv1gx2IXAEuAixdAuhnsJFvSlcC+DezncpXCvgHslcBX8VwPXANcC1wHXAzcAyxRzhYIxuhHpViJ8E3AzcAvCtwKr4F8N3A7cATwA" +
            "PAg8BDwKPIU0TytG8bPwPw//C3BfhPsS3PXAy8CrCL8GdwPQo5i9imxuBDZRvbrB3kD0W4h6G+47cN8F3gPeR/gDuB8q5utIKn8E/8egfQJ8Cv/nwJfAVwhv" +
            "A7YDslG4AyOyUzEKv0bUt8Au4DtgN7AH+B74AfgR+An4GdgL/ALsA/qAuZCNZwHzgLOBc4D5wLnAAuA8YCFwPrAIuABYDFwILAEuAi4GLgEuBS4DLgeWAlcA" +
            "VwJXAVcD1wDXAtcB1wM3AMuA5cAK4EZgJXATcDNwC3ArcBuwClgN3A7cAdwJ3AXcDdwD3AusAdYC9wH3Aw8ADwIPAQ8D64BHgEeBx4DHgSeAJ4GngKeBZ4Bn" +
            "geeA54EXgBeBl4D1wMvAK8CrwGvABtUo/EQ1tMs0w1ihGcNu1Ax2E3CLZt6qMfNbBVy8GnG3ayOwpu6A707gLs08hZnzVGauwxZlPAjSQ8DDwKnm8czsZGYI" +
            "GdehoEdAexR4DFiItI/DfQJ4EngKeBp4BngWeA54HngBeBF5X9LMvQozF6MOtl4z/87MhYyZL6NdrwDfIepVuHeCtg/+q9CcH9BeY4Nm9oDeC2wENmnMUF7X" +
            "zAepqVtRdA+K/lAzP0Lcx4gzXgHtU+BxxTA+g/s58AXwJfAVsA3pz9HNPqRlC7AMzgMW6uZ25P8c2AF8SXGLQF+sG8aFunmxzsxLgMt00K8CrgauAZYCV5Jf" +
            "NwqvBa5DnhUIXw/3RmbeiDwrgZuQz7gTZd0F3A3cA9wLrAHWArcCtwH3AfcDDwAPAg8BDwPrdHMuyjmL6n9EN7/EGD0lM3M13DWgryX647o5Cs6TqPpp3bwI" +
            "w/cMop4FZjLzTaR8Dt7ngReAT9HLF+G+BLxGrXsTtbwFvA28A7wLvAe8D3wAbAU+1M1LUew85DkbWK+iuk9A/xz4AvgS+ArYBmwHdgA7ga+Bb4BvgV26uY9G" +
            "9zvd3E2t3oPmfg/8oJs/osyfibYX6X4B9gF9uvk22j7PQBvPMcz5BjNvQdvPhXsesBBYRHEXGIaxGLgQWAJcBKzWzbeQ90KkuRi4BLgUuAy4HFgKXAFcCVwD" +
            "XA+sBG4CniHuugVl3ArcBqyi8gzzYvR/J+r/hvpwu2FGmfkv+O4wzKWIuZNacrdh7kaKtSilDVH3Gea3lPh+w9AeMMxd5H8Q/ocM82Ek+RpJ18H1M9OmyTXM" +
            "R1EIe8wwv0fMHuBxKvQpVD8TywvOM8CzwHPA88ADtMTgvgi8BKwHXgZeAV4FfkT8T8APwM/Aa6DthHsv3A1AD/C1ZvaiEa8Dm4E9GLUtNDro05XAddRr0NaR" +
            "/HjbMN9B3CNYo+/CfQ94n5r8gWFuJfdDw/yI3I8N817EfQF8CcwDvzYz80f06CfgB+BnYC/wC/AVkmyjbDsMcyeNC/AN8C2wi0ZgJZp5E/AdsNswCvfA/R74" +
            "wTDYj3B/An42jIK9hvkdjfEvoO8zzD4qc67LPMuFMua5oIiBfjbcc4D5wLnAAuA8lzFsocswzgcWARcAi4ELXeYnaMMSFzMvAi4GRjNzDEq7HbgEKS5F7suA" +
            "y4GVzOxm5ixmxpgZR/wyxN8E3AzcAtwK3AascpmrUdLtwB3AXdS6h0FfBzwCPAo8BrxPggzuE8CTwFPA08AzwLMu8xHkfRR4AXgOeJ7KpGX5Itryksu8jfzr" +
            "4X/fZb6CuFeB14ANQA/wHupl2xF/hW5uQngj0EtteRXl7wB2uczXKc138O8G9gDfu8wHwRCvAZuR/hnM3jYC5duJ+LkmNHzTnGci39mmUXSOieXsMt9C2i2U" +
            "ZgXS3A3hfC7oC4DzgIWmuchk5gWUZ5VpbiCmY/AvJxXQNN9G3neAdyn//S7zTfjfAJ5EulWU5wHTnI2o11DUBqAHTegFNgKbTKP4ddOQ3wTeAt4G3gHeBd4D" +
            "3gc+ALYCHwIfAR8DnwCfAp+hvO+A3cAe4HtgrhvTAYZ7D9OzCVJqgRsMBCwEXkU7rkL81W6j8Bq41wLXAdcj7gZgGfA6VKZ9KGc56CuAN1DGjXBXAjcBNwO3" +
            "ALcCtwGr3Oa7GJ65bsh84DYamtvd5gegbaXu34ky73Kbn8Ev3+OG/gGsAdYC9wH3Aw8ADwIPAQ8D69zmfSjrDyRdUMXTwDPAs8BzwPPAC8CLKPoluLswlOvd" +
            "5r1upH8Z4VeAV4HXgA1I0wO3F9gIbAJeBza7zTWoYhFEx8Nw17lJAUfVbwBvIv5duO8B7wMfILwV+NBtvoe071Paj0D/GPgE+BT4DPgcdW13mx9R/A6EdyL8" +
            "LQ0dcSv83wG73eYeit8L/zxMYR/SzfVAtQTmecy9KL8P+BCbjTwftHOBBR6jcKHHMD5COZ/R+veY8z20QaGMxYi/EFji+ZcklUjSCT0qk07oVZlcUbER3/Ly" +
            "TfSVXlcRtxneEw7fQine4N43yfuFG58v8TnPdZ5HksvHno3vCYd/5aYU31DkNvq8pYJa/jbleEeV2Al1xrtEWczeo6IWs/dF6APEVfSw8q1ErfiQkn+kMvWE" +
            "NYqmmR+rknLCLjTqU1VSK5bL7eXlnyFbRcXn1MiKL5B3bF37l1R8RcVXKlPglG9TGWuvqNiOosp38HQ74W3/GuQTKtq/4fV8y7+7eLe/Q9nIV9G+m+qtaG83" +
            "9vCSxhjfc3es8QNP/SM1uOIn7v+Zf/dyyi/U5n3wllf04Tumfa6GyOXyWRqGcB787e1nk/ciGqa6i/n3HI2PyHyNAuciDYZgAQUqzuPfhfiW75LPh2NULEJi" +
            "o8K4gPJUGIs16odxITLtkiuWCOJFGh/M8z3cuViELiFnrXKpxsf7cuEsFc4VIsmVaJhxFZEqrqZyMdbXaHzMtfJrUTRq2CVfx2vcJV/Pm3YDT32Oh76LqL6K" +
            "ZZy+nFItl6XPTUlaLn9hot9jvzQxgHXGcvkrU5Lr6raBWF63Hd8T6naYvLqCnSaNRPnXJgbxEc5Cj7qJnR5zY8jeIu9y+XE3U8rr6nbJTyQ9T1LK8m+opMNL" +
            "xEeS3kDNxNOwjnuYaUqRS+SjJakiJ+dY/v2tJJW73c/I6PERyibGQ+soVKasZ5z4OhyPtJlRB6QtPPAG/76Jb4X0loh4G057ifwOp73L498TMe/zwAcisJUH" +
            "PjF44FPhfGbw6rbBqcvJ2Q6n3OPZa/Cm7DN4sX2U5CSlT6fccw36nsW/D/Hvw6KgdcJ5RCR+VJS3VZT3oSjvQyZL8kf4sEpZUv4oS+rHCGiHyZJeJkvGn2XJ" +
            "9QkI5g5Dltw78fHMd8lSzlx8cr9GMG83Pvnf4OP9FOkKPsOn8HN8ir7Ap/hLfIZ9hU/JNnwO2o7PwTvwOWQnPsO/xmfEN/j85lt8Dt2Fz2Hf4fPb3fiU7sHn" +
            "d9/jc/gP+Pz+R3zKfsLniJ/xKd+Lz8hf8DlyHz5H9eFTMVeRpaPPwqdyHj7HnI3PsefgM2o+PqPPxWfMAnzGnofPcQvxOf58fP6wCJ8/XoDPnxbj8+cL8fnL" +
            "EnTwrxfhc8ISBE+8CJ+/XYzPSZfgM+5SfE6+DJ+qy/EZvxSf6ivwmXAlPjVX4VN7NT511+BTfy5KmXgtfH+/Dp9Trsdn0g34NCzDZ/JyfBpX4DPlRnxOXYnP" +
            "1JvwaboZn2m34DP9VnxOuw2fGWehqNMX4HPGKgT/sRqf/5qHsf/vs/FpPgefM+fj03IuPq0L8LHOw6dtIT6+8/HxP4aP/Tg+gSfwaf8In44n8Qk+hc8/n8Zn" +
            "5iJ8QlHzdkWXjROUOxTsGScqdyq6sk+X7lJ0tX2zKd+t6Fr7FlO+R9F1MNi9im68KksXGLqrXlps6Gb73W5ZphWmytK/JCbL5jEbRttSa8Xo1l42unXs6NaN" +
            "cOpGt+6SR7f2MMLp0qHir2MDq8PqVBSPN75h9E55FYTPjIrXR9ty6/1K5c1a7QOKPPd+pVO25ZBcunppRaFHko6iQOBBhYdzEK68VXNIawuHSdKZm1hzuUMI" +
            "PKTUlsvWJub1StKG0T2j/yFVbK4YfXSnfKiL1ck5Z7ZJo+T7FEm+X5EYNaPt/08zqFYn1LqJWQ8pFGhcp0j7qbXh1HStiqJ6Cm+WqdrbUS1Vjsmv2IzKe+ZW" +
            "OFUWQ3KU1lf+jQJrC38vaqv8W+BRpbTYkwxNl6xHlVREvai7l+re4tStVNbxEioKc532V9ZRGeiB2ymlLiurnM5KsfWsbOpp0pGBxfLFWIbyI+hBhaSqqse7" +
            "lVEH7ujfge5OufVo3vqR9bbcXNl6dG2ljF4xlMZS9JCMEYV2cVTrb+HJE01jlfdoom39SRvQ3D9Qc5sNTrybiLWGHO+kRipl0l0VhfnI0XxM7THUKWX5Ec8U" +
            "3VHIKzvzWMpiHdt6LMragPGC516tXHju1ngWBCrXaK3HYpgKqBgDUWucOlB44XFgsXVyFtlaJxPXfcxAW8tpkKzguuaPWONHTPIeIkk8BtxRCFlc+ajsVeA8" +
            "LouK79Na1zN4z/xtufXb8kFnbmS9/Jf17DUmjVIew7CXS4+DYSukJ8BAhqQxxe35B83A/XwGHtDkO+We1vI1VFlzeQ+WQH1Pq7amogDRR/W0GmuIgZu1nloN" +
            "PVq9tL65vae2Xa59WpHmb+6tfERe3V1RgKxH9aKlq7vrJUmntbFZ7rc4RgeOmzu6U/ZeL0km557Ta4+XC8+huXGCf5BbxyyYO8aZcJrL3ORc/pfDedOd5ILS" +
            "OnbB3LGdyplHpyjW0c1/HFn7R3lpIXZm4l/BE25RjhIopUK8nH0R2ND4J7n5z41/ppR8Sf6FWigW0Rl9fftZkE/Kz2LnUJ7ByI6WnsXIjpGew8iOlQysTu//" +
            "UbdP7b82D++Um09sPTzw+9ayxhMZ2Hx1RaFOTFzK22dyb+Al4keSUmce3VpaJtW+qMjW0YNNMOd9F/FbRm9FT+TfT5kmHSk/j9YdLrl0zMRtWTPRvF5BO15W" +
            "atcryAeebf4dD7d+wkaWSSMbf6c5baLiWx81WmnE/GDJR43SokO5i/TVrY8bjVD8RGiP0bqbBwcbsTOpDIs+Tr6RZdeObHzW0DiBZ01S6uQJwU7pbUUyFc3j" +
            "fUPe31Ce+QxkTeAZ+QmfurFNtZ6RXSrGBLID/NJ8WONhEvlpSFqPLS3qRJufkcvyV5ZJxRZfWkIwFEEyNi9UGhcqUvNOo3GnITU/ZjQ+BufE5IBgquqylnpK" +
            "ADR/yho/ZdKgczNw+DD0fHKadxiNOwzM0bTl8k3QBBVnmtw0TbdkTVOyB1g4Rwc+UIRwd3YUEnGcXbcqrXULvEhWOrdOrJrWbQbP5vSIL6SiP4GhtnHxZwkH" +
            "/dtgtH5tOBPukL7NIJ253Si3thuDr4DiS+SlWAHsNS7SN2AF1EkeWvOTs3qwDQzzFwz4NiNZH+cYHvw2GRyUY5ATLUVFY/8ojZJymOz2/GHDaAxsEQRha2k9" +
            "jet5rjU0xsK7oL716NaxQlCNxb4xVg68oNSXQhblMs3tmceH9luTWOlBXV7Jdsp3M3YTnJUu5WbWM3fs5jIpvsWL1pq9gQ/l+T61TeWzCFl8VJtaeYG+uqIg" +
            "V/h/cdferZIkpE2ivL43cBKyP6VsLHPdUUEzfVQvz8klIjq7emnBbX19I9GUPBIPG9j+mNoRQY8wIdUYD/0ixm61EBF8onbJawpvSIpBhBbM3SWLzSxQU6at" +
            "zhB2k8pqM4OnlJWvLrSdnErlB67ax3QZNakIit7mO0krt/K4zO1UqdznFrTCwzn3qSOtEeRAYVtDGZs3UovV2o1MHmldpLfuNSq6C/g+vd1ICmOW0sKa57oo" +
            "XAtzgUc6/IZter6rdr5Lmnueq5P4UistcvHqtMbFrkGXW518LVvHHmfST4YmVlOvAbNeWuiSlF2ydL5LUsdKi1ySdp5LyodYKXp3v2KFi2XR5r2izdR24qlv" +
            "jMZvDMm7DPz2AQu8y9WGAhrY1vecIG1kZ+5FJ/aiE2VSJ/OOADM1r1KQgXoKidMI1VzM2hPOYuVlDdvS19e8xNW4BP3LTfdvtILOlfV5D01rV6NBmedTyyQv" +
            "xsQ8ymxTXaqCSkei0hH0f+Tb1ddXx1qukq9D21tul++Gw8SYvIlFig6AA4edb/STM/367PTCkVWQP9sMSJcM6eNof4EaLxYAdZX6gvUguB9D5my4rZvF2Dg8" +
            "mBy51YXDMVSfGWWS9ZmB8YNLZC+MYPSJBN52AxqFJ8nvn2EJOeGkHF/d3Y1dfzs6TiwTUgqvkKlELuFQ5icGL7P1U8d16hDNvEuI5mRnfofZ/YKvtTKp8Qs2" +
            "qDxCk0RX5OXxTtU7jyswIBG/Y14hmzU+OlrgQ0cl0RHSaWCdVauT4lFRQOsLrSOCkCF3FFai/vMUzuDnEXsgWxG62vo6la7/81HlKKeiMrnxY4XxetQnxZot" +
            "kw5O9PWhKR+kWmckW8e5zhCtc/FcrsAnTutI/TIzWmdmtO5Tap2Z2brV1DpX42reOlO07n0q3eStExVltM54stPgJN66JBPkXYpsm1hFd2GZI1BSU9raZywv" +
            "y7/bWVD7DIdLSsAl+4zmn1ntz0yy9hln9hlIbPWhcEczRlpiwcqS+Z1uvug83t/SotvLxJh5AtzEcTfuZaJpnic6PeSIRg3bSIOHbDnZazUnc63mPNGZQ85+" +
            "1moPLczNtFYZ1uoIh8RAAmXeljLZa/ClutGlpFYqui0f+kvfd1isyhJ2LVvGpPeUI57VX4RCeMQb+jtwcrCpynXS5wat2i8MSSmXehRJNaReRdIqpI2KpI+V" +
            "NimSYUivK5KrQtoMnWmstEWR3O3SG4rkMWjF5xhSgQJl/39owb+mSXcoO+UNGmx0qEVcSxCWS+HpmOVMAyX+eg9fJwbX/9fJwoSCGdMD06Wf3dK9uRezUSQs" +
            "6d60FdP8OWv8nEkw2AtJl7uYC90Ng5l8m/jq4+05U/jTpZy5nkHRW88cRW8944oelLo//zobabANI9ky+dSuObCsv+AGUpGGcZrPG/mEJq3HQD2pyS8rYECq" +
            "gbYAwYeC3zK5EYrD696TMMlgqh6+3jY3f8N6A18qtDe30vFCb+ArOlho/IYpvci8TekttbYrYNNecDAx51OwvwRLPgCmkKRi1XR79nBN4R0+ZO9iyHbK72ls" +
            "s0INVLbAeV9T34Dzgaa9xZurvwfnGc34XOmh1cw1kTLtLi7TewI18S1oqU/1lsiS2dOm1tZi6/dpbVppMYS/dx96uENp02p3KNB+9Da9cgtUCW7Wwb9ZW104" +
            "ASP+idGmNe5UZEinNm5vF1cg33YEWnvYApGwdjtjcyt8Bk/TZtB8bGZtBmXzXilJSPSGVow+QtI4hb3HHM/7yVIhIpovUUSptZcoMspz8dg2F5X3AWtz8fLq" +
            "eXlvZrT0rQz/22g1FmmqfDKsUWbdGjIAIfTJv6C3TF5Gcv8paHwbh320j4Z/GClqt3Nm2DrglGUxS6lqj6bULyFemKObt25JbvlCN68Q6llSoQ/Jjd8qZKKk" +
            "LL+jA7u4dQvNiPsrP9Eav0ODB+Pezxh4amnjZ0xu3kHVKI07mFwnn3mWPJ8sCuVr8PNiJn2j0Ok7yQulQipRVcfkF/3p0eTzVOIZtlDtSXdjM2muxOzoQG+6" +
            "9Vs2ipZvLLe+Uoi30YByYmY0YCOvXZIOohrOyKrhYlHDJf9fahiZrmEkr2Ena9zJpcjBVbpn2B061fAKr+FTviRWaQwzs4XPTA+fmd5umo3KV/gpX+Wn3Lip" +
            "7NFKK7cDvdrIys/h7gC+BHYCXwPfAN8Cu4DvtMqSyt1amVS5kXx76PM9BX9A5h+Bn4Cfgb0U8ws8+4BNyNlHqT7USyvn6og5C555pAhwCXXEXEYS6ohrWeXZ" +
            "aeKXXGwd8YI83eES3uj5Op1tLMKILZId7bwoV5xZcJVjstWneAuINzYSb/hUhzmQtHmX/HdMO/EkV58rz9WtD7luUm79hpyR1qEitIiJ4AiMN/mSQy6YlzIr" +
            "4oRQa13MAnPV1i9Z2lzktLPU1q/60+aprdsyaDy/9aXoGEtpjid5VeGDYilUpaISTtC5IvQn2cmqW2dn94krFpXnO33Cdvob4RwqnBFZicnCcIkkLicJ12So" +
            "+Oat8t+3ItlWmWtDXOkR9VIu0/og2QTDOkd1vC5rftJrWueqzmRdoKcOotykbKRMHAoETqI0qwuPTJ5yEbH2fCbHuSIiO1V7SAh9JzOvY9g7GhVRjnemWU5O" +
            "czIerfUWi8g2lVQOn+awgcY5IaTUK+/JCxlkwT5lkfa19p0mLVDn6Yv1i3XpPNWzG3Kih0l7ICfKHTHxPVSMRTKJDg1D+AOUjDrpRygZCPwELQPOz1AzMGx7" +
            "oWeMlX7hesYhJCzP4sLyycGOpLPl3Afpg3geCpxPlmfh0dTv5F6+ROd7+UX6/E6WTFR5KV800+XGReqgcrFOPiQUlUaxXn4msVCVWLs0nM4kpve3dg7YGCGF" +
            "ebDxAnV/x/InT5BGSSMMw+3hNVyuU9/XyCSUluoM3yt0Bd8rdXWJtlO+Stcu0no3lrEVy7to1x31lxVdPh37cONiVe7ZuBFbm9aGbbfxQlXvaVyiksj7Db2f" +
            "f0yh0nv4yN6gU+m9GpV+ua5cqdHhrXoVnGW6tgLOcl2/Ec4K3bhd6xEitSewR567RvGprbcrVLPaeJEqNX/N2tQ2SCvYPF8z1QmiVX9dccxR2ZSKFcdUZFNO" +
            "WHHM0UTppcORjXSKeUwlqUXHHJPw6aNO7PIZ3mHJCA+POJYi/oYI5JbRbxdKMtr0UX8ur7xab71UDVyitl5G38aLVQNxrlEnLR81rvFylSUDJ8PRl406uXGp" +
            "qnLaocs4rWrZqPEpWtmyUdVwJqQINY1XOEXUpAqrXTaqLkU+fNmoejgTl436eyrTKctGTYLTACdFa1iOQDLTKct5gonLMzIdvpwXVLschWfVjmk8lLndnu18" +
            "gdzMmeQWPo23cia5jTPJKl19WiPFTnsGzmpdfxbO7brxApw7dNeLGtfo+IlSIOicPJXWY8vwaaTU6d6zJFLqdK5+YpgNSk5WbpsRuBI8Tfcl3v+C0tPOCbXt" +
            "cm/xJFL6EbxKpZsKeXU3psXlnPfwiKtTEWaba6NzXt1mtqmrC7E824x60h118lE7ngLz9gSCw7r7+to06GWH6aqnZId7v2LBUaFgMEPHo607fctTym95Ao+r" +
            "hbbKTzADI5YWFjlXTiXWapXb7tbtKiXk8SelVSwnP9mEKt/6+WZaWnQQvwNqT5MCd9I4INVg0kSY2ZWP6rV3qfLc5XLKwA/SUU8hjSQFyySygtrlpBXK97LK" +
            "xxzjPv8IR+pzUrqg7Lw8l1O2nFm2nF029onKNVSBsrbQ41xg3KMmFUzsWpVr+8Xem4p1DP70VaTJ2QLhQprtdoeC2qi1q+kch0g0D67MbK4B2VwDs7kom04j" +
            "lZyMkd20NeKLPY9ftrLKJ2gKKrrTl3WcEFirwk5C6sHvFJ28T/XP+1RmXk8qL+s3n3rl2WwZbZ3LHI8723RMkj39yPPFCQBnytXq6oz73Nv5fuFytJrbVfSV" +
            "hju38hkxFSlFQAk8qLYul9fQ4Qf68S1L0xY4ag8pD57ab5lKBcCfW+oc+lY+O6CwhwYp7KEDFsbvm7I2wIfVzA3wYTWwjnfocb4bOwSUkIcS8gKPDKjUoQ1Z" +
            "qdPmvMCjg2R/9Ndnf2yQ7I/tN3uKB5TsO2maR0eAUA2QIeSkxcjYznx+IuQlU9UU6y1/rTgoq3xRhAo7nGWdj5oKxIwXisiCtSnmKAg8wccy10lMYZ5wzYCE" +
            "9/RLeA9PCG+haFh+smHwe5/o9BIpdcVEtDL9joIpfX2l9er/c6N8iyzdoS5RH1DXqdIadb26S/1ele5T92jfu352SferhUJDgvrHoP5do5Lid60qqe3Sdaqk" +
            "LZel61VJb5duUCWjXVqm0uHSclUyK6QVquQul25UJU+5tFKVctqlm1Qpt0K6WZXyKqRbVCl/rHQr1CVDuk2VCiqkVapUWCH9lu5fnudHGev47veSjp1tp/ya" +
            "zu7We5xb/cqX9J61oj89gSf5cNDFZDsFnKtmRwxu7q1cT3cxOr9vfjntfSXtfVVfLe7vK1/LKPap5ChTsU+pacm6xYuZMMvrzZH1pvdqaC4+tXKz3qYO1+l0" +
            "2xtAoteTQdk7A8FNySCjE4jKjcmgQhdIlb3JoOqtQLAnGdToeLByQzKoe8HbXvLxQ8wyw6WOOKuvz/U/fX0D//1vXx/ifofaSpnu9sTSJ0NbdOdk6Emdnww9" +
            "BecNqBPO2JbWZxz9jJb6Hf2kRHny6KdX7Fx38x1eqxeHIi8Sa0nS71TN433bSO/o6/T+Fjjf13vFkw0uEsUhmHNB1W/D5zZKUq+x+RVU8p6Ib/4hWSwIFexf" +
            "51wGZbwJULhtpWFOhenIzU1hwvHtlJuOPPuI7vTtGUro7ub7tLAv6QpLTz4W4DWf4xLGHDc1S51rP/Kn6vstl0G7uZlc+ZFeu5sxJz03zKxzXDxrUYXYh1t1" +
            "nvuUWr9snZJBmNR6h7KciJO8EzJSqoFTeDteVZdBZV9epi/PzqgGJvH411LxqXJSQ3SQaDIfErI2uXpRUyYvv8N5fJSyzTm18TLG0P3Kj3n5a2ntkQdhYdoK" +
            "NWKsc4/AxzAlfMTwFjv6QcZ0uhDRzTUPYTDTSJvJkUaTu0gn4NV8mragPQ7pszSJ9l1PprjLoXU8xpGWHj4aOYFJy8WeUVZydyphbtnhd4rNmQJQKgY/Msma" +
            "db7VZcx6Hp91NXvW1fSs5zmznidmPS919cvzjhCGrTNzef15II833u0wwUlCe8osAWNYODKjBFf/ElyZJaQWBekoDguoGSygZrFA8ihDTbOAvF59WHtMk3rU" +
            "PLFJrKLH1XQeQDep2DFU7BhPY5eok57BJlEuPYtNYqz0HDaJsdLz2CTKpRewSWjSi9gkxkovYZMYK63HJqFJL2OTGCsdruuewotc/UXI59wUWqUpECQ+dYAk" +
            "2di9H+mh0kTRpRE0es65GQtZzT5FE+IjeQCrLC38kyyUtvfUwqOFd6T1nmNZbFfs5F11Smcq1GSuFFFM7QeqUNv5OtKtrWpSZlVjezlXPOg7l9+X8XoDH6pl" +
            "6jJrMvmbjVa9THdWcJlruRO/vNbN6GnYJO8CR5vsU8qK83JTq5UIVEL/FSPEVNGpqYRU2qjJdxeWkn0nBA3/Tl7GIycvL3MvQ010rzxYPJpSBnHCm1JI64UO" +
            "l6SMwyXnHl9cMNDQZArP91S6qs1P6sdiILnI5YdxSwsvo3ZW/swPc9I6EAt8ojoPs4SJhnCG6cPNFxgUOfmjndVslkllObUfq4zf/KHZc2ldOg8z8nVKVY46" +
            "vUeIYUE0sv/jrtRjCFMYcqmE1LjCs6R+Myykkaf1LoUKjgszoEzK8SaFT+vd6RgRd5ezG3nK6MubWPmTvsw57/TM51KKpinX4Zpyh+uoVroUyuIezlOFybND" +
            "Yhh1eWeet9GhZDGC0A/zM5+75QcmlfnvIuEsAvw7eVkZW+ZNnsSiSLacpBgXJ5xT9WW1n6pyV6fXIRHbepfXvsTkMjnPneIzL3Ej56C8FOOw5fxlZQEnUHUF" +
            "RekMBZkcJWdyFHtQvkVZrUjvqxuVH41fDOkjtSBTAPWqdAHqyJ/vFUlbJEsbuZb6IhdAWyCAyqU3IIDapTdVugLdBAHUTj9CyTGkzRBA7dJbEECa9DbXUt+B" +
            "lqpJ70JLNaTf0+3kZSwtkh44kFbDMi1iFvgy6+kMhQNfqZVzjdXcipxrcCvyLGM+P6CgCV2aer3TT5713/k0h3S2kSLxGcncIbTAiIoCZ/fVMyN0bB3ioU7/" +
            "9LxdZ4l2zTXq97MrhpR6OfqTvE+WRuliLm7mc/EZ5qI9ORefYy8YK32h0m10GR22Lur/6PPowHY19TA56y30Dr7iSWCWO+HA12TBF452WBOEnWJsS0hFLU8T" +
            "KxfQiFBa/gJrZP1gR7Tl9XIOv+DdRr/4kY6gl9Of8eY9oB/wmNoxjPnestDghLV0BNVczv3UlNpvVJmeyg5+fJTsOBvIMDtE2d5kp4gS+Daj62ywrjvEyvMH" +
            "7Xr2SUl5PTtk6mnSqECP/LosHcVu5iOwjc9feT6maa06YJqStr4zU2Jf5UNODE72QGVJfVKrVzNU/B/V1M0VC/xEATV50IaFACnu+H/O8O/N8P+S4d+X4e/L" +
            "8M/V0v6zMvzzNHH2pGTqh0rgbI3z+FWCx682BqY4R6S4VqS4zmj+kdX+yCROvEEQlxnNP/HXCLU/MZlHLBcRK4zTcp2TPNiJsP5g8cFChFUIWw/23WkGxer8" +
            "HMHwXsGf49jijILmbr6jRnP2z0+pYq6M22JxXFdUnRKdrsobjWXOMd186vOyDMK5/QncZl7Gb7y9GUXcbHCaeKPzhFAcuKAIDvsveggDY+ZsVrtAkwddTph9" +
            "Oec6dbkqjTIFP+3i/PQdP0DYTb+vk/aIA4TvIQ/g9PDnKW8qkqtd+oGfIIzUNE/xKj0ta58bcIcrZO38FHelBWTWFXrzLjE1uxj9QEBt3sOcPVRt3ENvfUpT" +
            "4lPJvKDT9iPsWjex7gzuyDAYVWHskDXQ/J144Pgdk8mEbP4+VSeNYuP3jFuUSwt3pKT7OWq2yDtHDaxVoR/lJAkXarz4NGGJJgxUIx2degnnxPLHKPt43Y37" +
            "mKjoXLW0qNARm+eqrVvlBYE9Ml307L8ZzikxhUZaa9XUPuFK7RNLieltfldMtpt4CPmLqPgXUTF/zFLH8xaNEYnFq1BeycVCHZ0Y+Lt1SXrk5exthlKW8wY4" +
            "x9gZssiVysSyM7kyBJRLCCiHL35IToqr9gfGuOrIV4UauJyWCZ3wOmF+BLQsg+AsrDTh3P4EsbDmO4aru/Iug3Rmc5njYcvmi+dlvFvblKLy1G2uB+PUPDd5" +
            "BOlymMZsnKuo3oOcicBs09u65nOEBniOItcpHf/zf9LbygfKbuVHRbpIu1Zdpd6pSpdqHrElb1HomhObsYLNeBVfg3sV2pLP08g8W6hJRjnt264K6XyNtKNF" +
            "GmlHF2ikHR1JP8V5hQ1xQyP0zwz1fsBtDX9Edg9/eLl2qWOLXSCU+wxbjDlrsG7B3DpnHafnj14tS8n5g8hUvZcnRSY3T2tr5WSljhFHl1kdjmL/oVy5xiie" +
            "ALF8L7VCW5vSxDRQqNIetoZsIWpGxRa0FbSNWdELquSjXIq3ZJA0PEZI6yeExSkaPKw5+eOQ/pfQVQ+yR5g0Sss6ZMWcKHXOA76lmqSBdBTUzoNXqkMOfsWW" +
            "wBVa18Xi6dsVGj19S4qBoo0O01wD/3DHv0QLXKm1Hh64WnOi6H09916PVH/MSnWdFrhWc+JSyUTUMi1wQ2bU4AoOT56+Hh/48y9Elzcu1+TBr2PIzF6iCfca" +
            "x71e1LoCjZ2MKc5zficEQpnUeKMmOwH+K5mDPuRbFg+vRIbkb+p40PE13iTylFortNQKC9PVTlK8rk1JwQu1xls0aX/XBojOquXCVC0X8lpS+dT+fbxQJJsP" +
            "AX14Zp/mqxl9mq9m9alMsm7THPG6SqvTTlwp30pPux6Un5afl6Ujt8gfyZ9Br9vNliiXKtLN2o3K88p6RbpVkwXbVdAvvPhPJJ8wiLeeNORbzeR58HRpbsXm" +
            "ypVGz1qS9b09kHvWfK3ypjThXM06V+NH8g7hSdV6Uq28M53ics26XKt8PE1YrVmrtd56STraZXgOf7Ckvzm1Tlx2G/yyW1PpnEcbeM4jFMk2dT529Mwdjg/S" +
            "FVqcBADfHpBQd670Nhq1z2rO78YMh7YpgybOYjOOJTMPLKDZj5eTCle59RyNujnSep67JA0CL2jWCzwkzgWw19S+qMnWlxAENJD89IHbfD9hhhfyw43964Qe" +
            "57VxU1LA0U6Rw3XC3HQ58OXyK2vxy02qIbe5jw1IUNvHZP5Cy06/UqYyoc/dQIzEM/zI1cwix8qiMLRjmA+kapZ3k+G/v2TnZCTLxy4qNORuun4SijEjxbib" +
            "jH2+PSpiR51PN1eiubyFGKMiXkled2exOKLo7hwm7rK6U8LajTESv/CD8lMi7sEyY3vSsQfRHY3JqZtopykSr9TcGG56j87ft/Lw5mSsV0mSNqYzoFfF3i+T" +
            "JfVmRQzz9iQjNmRFlHgfTEb0ZEUc5IVNz2+PQC300dy36RkXSJuSQXGBtDkZTF0g6dkXSHrGBdKGZFBcIPUkgwMvkPQR/9vXZ3yxrw//jL6+4X19x/X1TQIv" +
            "8Ask4uIAMW7IbXEmckKq9VUyBMOstOii1EsJh8Rn9WBKSccaqVk5uPINI3ldJDZYp0AecZcqV75pkDlh7VW9Jzo3Cmdl5X8zlf832fnfFPnfSOanuOmS9aNo" +
            "J3eKrbO1dGiYdY5Q910jx6fUhUMQPqTyLUM8FjxEvAQ8RLwEpDjd4pY8eU3rleSaP8R6VXOozsgc0rgBW4M4utK46aA7Qp544JBAj0YadDqB3D9Bb78ErH+C" +
            "jf0SKP0TbOqXQO2fYHO/BFr/BG/0S6BnJeBJ3tKwWIfDO7y06BMuyj4xKj81Kj8zKj83TlNJgo3gEuw3dAJJY0Wq/m/EjyyGrxWHFeTNiHF+tiuUq34Rwu6g" +
            "8BOdNDWEEZBeN3JepQXMH4NDF6j8wnCqcIyY4YG3k7aQE6LCKr8ckOydrGTvaI6tM7z1TuU02XpXSw+IkTUgGc9IiV0OFcxzqGAe2rEp1PielrxuPDSpY8wX" +
            "HJOOOcTRATjPvp/0DrM+SHpLrK1J70HWh0lvofVRyos1v9r6WHNkXvJ37gVJ4chJ2MY59eDky5w0neye7QaGQRwvHTIwOovCzZ7GT6D4RcUGBGE2oM7X91Pn" +
            "6/3rrMyq8/UBdb6eUeenXA8tXpq6fSOJzauuKPBmUXjNFQUHpSvemF1x4WGi3sbPM5euK3tVFKd+3ZiqKLOPG/fTx41D93HjgD5uzOjjF7yPwzJq7h1Yc+9+" +
            "au4duubeATX3ZtT8Ja85uayy6tu8n/o2D13f5gH1bc6o7yteX0lGTzcMrHnDfmreMHTNGwbUvCGj5m285oMyau4ZWHPPfmru6V/zcdCKzuLq/MAUWZRzndNI" +
            "rfEshR9tlB0DRb55vrDn5yty8wLhXaDIaZ40M3iyzv2S2WtuNqXXtM/NXeb3pnTkQvdl7ivd0lGr3Pe5H3JD2V/v3ux+yw1lf5v7e/fPbul1bbHnSs+1HmmL" +
            "dqfnttw7cqU3tfkFiwsuLpA+005fXnJTifTXQzNP8FfxE7vzNXryczusUUO6Q5P0CulOTTLGSHdpkmuMdLdG53X3aJK7QrpXkzzLZWmNRpcpazW6TLlPk/LK" +
            "pfs1Kb9cegALrFx6UJMKyqWHNKmwXXpYk4oqpHWaVFwuPaJJw8qlRzWppFx6TJMOKpce16SD26UnNOkQmMGwEYZXSE9p/29tXwIdR3Em3N3VXdXdM5JGGsmY" +
            "I1nxM5Z2yXgHnIvcJFkkxwdDOJyEZMSoFQ04gSQvjv3y9u2f3we2AR8YbGzuyBdgG19gbhyEbcAQfMyMbWEMiW1IIIRwhjOA/u/7qvqY0Qiy+97aT1Nd1dV1" +
            "11ffXdrxUMN2SztBaDss7VMAeS8xzXjjbmOIBY4mLXVfswqDktbNv2mhRwWZQGRt/q1IClGzMgWprypT/RIDuiJ/u4VsNmL9QwLQn4pE0FrRGYUsKFA9kdHC" +
            "DB5w8YOU/CsWurSAxdSrVSQGji1UE6KksoZ8lHb6BEkbzB4QL35+oyo/EqK5mdh8jEL7szMZSwDIw1pn8dYkYvKz8L1MwByzGOtkx0w4S/ujOUvfo5fhcOMv" +
            "6YP6LEObyY3XyEr4IwudWfyMmfGGC/53R75Tx6ZcynVZcZqLWPM+FpKNqwSSjasFko3bhiMbiU1cni2JRqnuG2EsGaQqHRB+lTynySHPic5Y1v2uT1xiLJwC" +
            "ZYTeTAOuMmOaiUPeORxWmHvdGve6pU1/3SKRHZGlxO/If6bjHxYxmvpmXyLSM+z8Z7ZIKQARmKLjQwuQbTEcMnn6JdP/biFNe/rP8MFRZduKh4IorGSjcH+S" +
            "8G1oj8ODqcKsVek+4ydMz71jtedOQc8t407Rx71jGdPfsYjk5bk5JM8YN4cTKzQ7mxu18dtO9pvN+l269p71mjRG+cB6TN/KHmba+5YrwdLfLORivmKhYBEA" +
            "kim0VwEsnaq9BmAJBvENCzUR3wS49HdLewsAEwRvA2R6x9JGmzyWuCZiezLT1mnBDKdPQr5lykoUu4y0oNYtjci6wr1PdPG3NCk3UDZYclf1hlx/hrtqGDUJ" +
            "/ZzfzNS1jCn7KHcW9I4JbS5HlwT/jm2fHVny8z6h7WP+2bb/U5wzQ2LA56tXmCKRVnxSiR0/0qc3XuKrSD1vob5E6utEbJ48FXdG5rRLpEramSm9PqPkHpZM" +
            "WSm14TPZetKyyGRV/KS4jJ9EcbJy784GT2fVaIBQKQZpxonC6xXtGUntOaFvOalFyXxSo+UNPWVA8oShx+7QuXrFeMPQMkJO1mUcHUjIyXpR18xG7XKuWZZ2" +
            "Bde4pc3jmmjUMqjXekE4e69aen8MzvoiHvTFwkJLUaEHSoFYpVhYY6GGSJumFU8egMjUxZK3u4Z4u/J1M+SEBhextZ2adgpaV63+OD5xr2RD1mDM45OU3RhA" +
            "27Um31fS5actKXChx8J8HnKQD1u+bxn1qj2ScQFkvEdl/CNkHBdmXMALC+FtY1VK5deFK4dkuZJjSxLd1SXhiDX7UNxPVd6RPleVue2TKwnaUZQiFvUcJJci" +
            "yaUwuRxJLofJ+yLJ+8LkA5HkA2HyU5Cc9d31WBGrBXijejRKffVUOC9IrS/iweNVPBELMhEdX1P48PlF5hIzsIEDFAuFD6dyM9b05seJeXqHFe30KhHQT3x3" +
            "MymNlId9IU7Us9bE1K83RqJnQrTpuEAABu+7d5tB5MzuPTX7kNgpvxh1vaGyj9qhQ14lRvIVUiuc1sR8RdTxo7boG9GhB36X56MWGr5Cbf521pey+zp+rHe4" +
            "smAqLqI9FaoXu74AdAL2IBWU9jtfRYrUbFGNyvQLjPQlgtl1GqeTn6Rr+O/0PxhHDW0prxQLXc3RadhiOg2WcBTbjRExN3ZjZLf/xdLnxxG4GAviaPjMFkKw" +
            "1DavhmCZbS2G4FqbL4PgCBMrIbjOtldBcL3trI4XC7NN3+46ApEGiuFk95gl3/1L2dfp83xxam4OgKE5CM12m1N7rGJhj4k2iyRt/hHAsFDUjAaGwhMocfYE" +
            "HDlo04jr5gS0DksZKcOzUuZyj8NPyk7ZaOSItqvw7oPUB/CO9+G7vuwybkIpV5oaff1DrAOg/LGaljkLrQatzHdXTO1xIG/z8qk9buILmOGIzHC2zHCiynAc" +
            "ZQA0OXNO5YsEvfhepOhzK4tODCn6PJlhksowIij67MoX9fii5NndWfw5q5TnnkPquvjkkopuOXNadxZ/ziqntO7x+DOhSBKvFFa4woJX13L1cB09QJbr/Ycb" +
            "OBwJnzXNWPMi9rGiQ7l9lYpCazsqJwyVqFRveV//yZfgRlwpzlf0s386yIS2YSBRLeV/ABfJc5Qqs29PDpSBHydb8kic7MiRliBrdIacfQIcXw8s4UnTmWW/" +
            "oQ8rgFR6D/URvYdVVtQBJyWopwox3hBR5UsqvFRpCM9W4RwVHgXa6itz9XkoprtB4rn/epNRNgZQ0lux6ZUy9ecQfdjs+xt5L07+Rt6H4DHLGIyjHw82vS70" +
            "OrQ/8W8VHkZKMHm+nyB8xvHJXcZK6ENou15MaSP3kusd6f8ocA80kBiNxRw2ytJS1PTMwp+goDi59KEIlbSOeSY6/NnOYIWOfBKKOiyLguX3eRQudmHD15Ee" +
            "3W9tfUFdYJ+K0sNWZX6DhjbEE/FdRd5gh64ib4w83xR5vtkmF5JfQLznNhqfPrtqkc+uoaQWWsUSuH7G2EKOOJ6RmCRA+VPnknEe0vNDNf0kfzpU7YsQ4LUc" +
            "/D3jK5kYUvZkjNXPJfcbGeNGrukXKmz/i0y4sfepDyuoD/2WvqIOx81YCcFKm62uQ5LFvLUOHdFZa+qUzXZKm3IgcQ8a65RongbK/vCWyQBT9jt3BSt3XIFO" +
            "HFEhYo6mlSU3S9o4lSWDSqlQ00yH5LBnImsreF5uSwvhb8GH82DqO+YxffqpoXOYk2WBZOlJzmHyB1G/A8ghePA4YLAwwE/DE+qXbTNKaAf8TXJkc5rJYomd" +
            "rFrbEFvpaJLh4Su9ReCWgh8PmFU6t3EfdVKmiA0KJ5JWiLKg5b6pUdUnWys/2Vr5iU/jrOShM6/o91ZllVZ1lTzyScz/ZBWP6rRjHCdEGpXOVsJq2HyugmeT" +
            "pTs1ZYRq+i9M/0Vftfkq97PwIMtsqcqeP2RIf0qHcKXa3YeMroPGeVr3QQOmiTZybj7B5Ox8pstHM3zk+DiM14M72T1My9jrrZCfeBOgMWg2CHgMBL/l6KCq" +
            "j5MK4HKOpPsKjiqAXzLjbux1wkM30264w9Z3w8K/0zb2QLAFCCAI7rLNUh16Z7TKGAi+D4K7bfE8BPfY9p/rcBc5L0Bwr+2+GIU7IQQoIqzZYHes5vqUgTJ5" +
            "ssLNXgZqsFSYvL4pp2noiaGv43kTPT22TfOt6GGdO57p8Y5b4EtEaFKnrJdGhfD4pY1IxLVDZpS7ork7bqmWJ9HeHZHGUkork0XCgRJuD7kL4akkzbjHQtVT" +
            "0MQ+ZSqPw4AkoKUFNCK9CTbgOVSEn2bM7nGwUW4ig67JLsTt5SqD8Z6YF/OUi7bmelWNF1P1bHM9F3KjM6lHpOHel5nhxs7GgX/c0t6q810WShRhAcsuYJr8" +
            "QKWRR6tmrPZK9J1XlKpb2Sthb+tF+XXLEdreXzGg5DSWvAFGXkGvWkVCSUUsAL75KrZmVPiNwjqLqHBIWRcxOL+yixj6TviaCSBU+oGtcoR1WT2ZO15eT+aO" +
            "V0DwpmPNr68oz3eCxYY4wfqvIZaQap4t+ozgInqKkrB1gvQbNXd6Zw/PP2t4vjChsV7ZTnK0nUzfZ5O/qdxVkJC9ipF7Fqg8jmmLII1cTUG/pFXl/6UR/HoM" +
            "kLk+Bzt4f/U5J70uhkARqlanmYSLrWjYxDB8U1fcz2TKp9QKW7hv++QrZ9/FfXyshullIHNjymdNKIUz/ZSmvYFq6xkIJVMA+BIX+sosxOSU5CHpFkP1d8qV" +
            "HrGARBekaVWKqGwgfQ9YCir8+e1MtKi8vF+yjxCQtiwgDlZt29H0gwgBWXorKVmmH7XTI9KP4c9Ou/U8FHAbahiD45v6PN3w9bKNwt08cJPY6/tNiPt2Q9K+" +
            "jhwakB6nUbiHrzsZUUp5ztzL0yPUEuxFDwNKL3UhORDqWMikWdHFEi7fg/2JtTb/Wqo/tCY/p/QgAjRXVuhE0dxKNTyjtfturvSKjpV8P5zdOIximy9fj2gH" +
            "mYUzWg5KBmB6RPe9HEn8mGq4cuAZafY/2yS9VpMAlcDCJTKhLPqbv4JFQGPro42tjza2vl8aYdZuLHzaEP20AT4N9Aga+lFT6eKG6KdYrc/GRcv5RGvyIHUj" +
            "kX7SlpohWE6CLIfxARMk3xHNmBoLE+kAUYhmY+FM5NhISzGeOkbmWJlKyncrO2xjKpnuYzFNxNeUT2dVF55U0URhfAo/SBJzM1mYmNFX9C3vI2amfD8h1UBv" +
            "JtDvmer9BLWIEjTW9BiDIUqcXUXC0JA1R4esOTrazf2olXVxc+Vot6pCadSRlcHmmSvNW03tfn6zdbd1v6U9wG/lj9u7bG0rb76Vo6/K2zgiA2sAGQAqaC0g" +
            "A0DlAIVgCVR85UK7naOp1nrCBTZw9Fa5kaNDgb+RMvImjtJFwJvrTtU2c61eoDSwQWh3cC0xBpmwjY3Ifm0i9muyUbuTa81C+0Yb0CILdP8wQbJJv74hvcEo" +
            "pnfZrend8LcH/vbCXxH+SnZ7ugx/++B5P4QHbEC3Buy28N+kWPopTDyIEONp/Dlk52Lt42J6+hn/4Vl7kpb+A0CTJLp6XAxE12LAnJZAuITpqAN5uqh3Y5Jn" +
            "u4MOrQ2GvqKBTq1VDXRqrW6gU+sWCJ6zrdsgeN7mayD4ky3WQvBn214PwTuuswGCF2x3IwTvurFNELxoxzc3FNGXa8BgpvOhFJ5ufbrmlCKnG7qMlifZpbpG" +
            "UYSucJYBEkNQGZAdep5Az3ax8BA6ryWmNaSekbI2SQjo8dAL9CryvfiQLp1IIwMkvdWPuBDx3UsDtsLTR/1IHCJH/Eid5wRGtp4bPsbCx3j4WIfYNKBoRY93" +
            "P8SLnoP9AFwHf2P0G6ffOvydZHX3c9QkLxYe5r7zE8Di6v1HO9UZ7aG+Drc4Fv0wT3ThZ9voM8IExKid+sZP+m4bTyBjv7B9mOp+vA6fMOd2LjGAH5CzyW/a" +
            "3I1dycLVstvWH6NlYjwOwSs2ewKCV23zIMx6P0eyAygOmPXkBYjyA02PylglpOj9ifWdl3OJ9cphyx8BAj/9Fzv9kp3eYRXTL1vl89DDn2cqfsyNrD3lotxv" +
            "GysDstqyZnCQBi/5WfoYn/Hzv6rP7dQgfY/p5OlUlnKTXwqNYPDttqpvdfXttmG+Va6KCTdL/ly23sIiNhhYxHl4dHu+Z8I5Nl0gcCJkLrQG1o7Fwg6YiqYx" +
            "OOiQ3r2DY5DfwgqP8PzNrA0m1f8mSGxXiTAv32KmG/sVTssrhJi9ZusvwES8bht/aYiQHWcosqN9bJGY4wqnOVAa6rGrfSwg+Cm9Y71hTF+kI1GPpkWEQzrl" +
            "wqO8w9FHx4j78W2su6xXrIlX5Jp4t2oVNDNcBWNz17BSylBroOMapqPFXsoYWyzs5E3fBQQU37Pq90x+Z1anm/DdYzzgnuWuZ0W8tggTyRQwpY+llQfYpgML" +
            "jJgEI2Ql5WhZ0OnyWLWc9g0OQjs17T+Qf3RK2LU3bB12zeP85GkKb4cGyz5Bh1TvEKqeYVmxxO8jY/LyMMZjge1YMEyhzYmybgIaeH1gdSXdJ03eFMp9CYkJ" +
            "95OSNURZE7v4NBIZwEG6i2QMuQWGXIxt7eMWGCy7m+vDGdYSpwA+69QX62v1DbqWsfYTh/BD8tH+hCSnfy9P0CfhBG3TOrDvd0T6/pY9fN9htrAWnLCQ9xo2" +
            "nknbSWTLART+3+7if16lXxP2cA/HHu7lxAItRnvYifzQn4QdfNfW+xK04Fck8KxkKxMIWkM3stKYgVZhO8G/kGwI4J+UZhSOJ282plyIZ7QUJVU8ltlu7O7o" +
            "eqIxfcM21kKN79lsHQTv2+btEPzDtjZA8IHNNyZyS2EzLGX6lIHcMlYsdyxjBpy5+c3IN0NfAAiyUlrcIuCMkVIfvARSWAWrpvTwnMD8XHnb7hHF9u7HOfzs" +
            "hGNNdO/juWsZPGSvZUZurl3MzrX13CKbgCLQ4YtsJKO/wypd+n5o6/clsCvGAwmCuFsNxSr20YP93OckWsRJ3MUlvT3XLqsayhU1jGNwMG3SK6rYIat4FIKP" +
            "bPY4BIO2+cR/s0JRKhzg1HEz11aG/Y5+23qsMg5CGQcBZeLoYwlO15Nx7oAWRyFpMbvD0HLXIU86ex0NTe2GjzeHDM1B2e5D/72WygpvYGVs8gA2OXsDsSUm" +
            "oOncXKO2g+gt6uqvwtM89d0I7UgJZ6yTXA7/MgSftD9sBFz6gL4nKOT77K8GYYwYFY4faY3qrUC0cLMhLbEvNiUdTobk84jc6Zin64VDPP8sLzzDlcrIMDZe" +
            "agB6fZUM7BL6fEwNEsNRjgfAsSf03bq2lJuozbWFoU96oAWeIvnmQY5miRORn//qx7rUhqmhOtTsVMqhaSxwmmoMhJqtoL0rWcdKBruvzvf2AqeLHPT/mctt" +
            "LKKtmxy8MVye1IDuxygECumPuF3xOWXQjl0rOatrmd6p/0bd8+N75f4DEUn7ydvumTgkPx1+RP4pX7XNoa/a9GKenu18nIfc4yadr2V01ZSsbrixhF996Gj7" +
            "LNz2LxkV2+fqRto+SyDYabFljQgmzWsb/+fbfikrEwxFh7Qptk7qUSLcDL6CKcujOVK5cJgT4gJAYmm4KyWwaIPZgMEvw0KEkS/DyVfGYw/mhsAEQzBRllO0" +
            "lpVxSqqARTlEPBAQNf0CDwoi+KV7BqzdM/3auYJB0SYQvMLVQO3QsB1YAjpKwTZ45ie2QdO+i64zVg11nUF20ErUgGiM4gZKnEjeMkO/DO1rfF1A5ms6Nymw" +
            "o9IKD5vpc9fhcpK7qV+BGNYvtxTtvcktd0sOQE0fAFCrHqfr/DLsCBD9gKYcpRO9SBfLnY0uNlaK8EStrWlyOEDL1MUxbcSGSwGqgkik46Nk7QF3TrUwFWs5" +
            "TNedhBbi1WhLdLSU5uYHhka8qPQVjmJF+a4Z9hmKc4k5w6tSLral1Ot2/PBiu/ACx3OoMXCB+iJXVB+1XpetV85QH5bGUk6QoGziyDN4+gCP3LmSvtGJxm6q" +
            "iN1cEfttRayvIra8IraiIrayIraqIra6InZLRezWithtzjpf7J8ysLeJFDnMctI3OM3+C0YvYurF9eELk168ITmH6evCFxa9OKheXBu+4PSiX724uqItiyti" +
            "Sypi11TEllbElkX6IKj8vCp/QUW+hRWxKytiizB2vB+7CmLSLcQVkrVLklh/Vdh0R1z4JnjhtCmRcQqlOaG/BRIVfllK804eSK9xlAm6XbjG+qZus6AAt22Y" +
            "a02q/XpYsJk//eFgbc2krfw5/gKHE/uCheJqoWVciZ8/B7sZNvXzHLfzLeRPAPY5+vT4E9f4qcqlx7vkUKDE0KHAnzk6FDiHx93YI2ZILK9zdCKZjZfhrLjd" +
            "Ya9AsN4xX21Ex+XWaxAs5PzSplf1DY6YDcFGx54DwSbHmQvBZse9rKmaxibQHyWx/Usj8rxc+AtH2UKib2qPmRpJukpSKQk9qi8ytfwdDJ2X53lhv54yVpLf" +
            "879yy+P5Ab3wlF7C0R2dGX3KJAPtKUefOnrMJNjZKR1+tVGDEEAB2Zfxg5TmWeRLHJ5SFvkExyd4hiLR8zeirdZyiNArPAowwX/lBZ/4T6jtBHFoA9b8WfKX" +
            "/jmAKtmr8IuM7leX0f3qMjo+Z/RIdRBR1WV0iFAQVgoRWVsZxRwo10y/aEhaxS5HOBI9Tm6R7jmFJfizVLVIenD/fGncIt3EPG6NPF+oyhPzbDgBTwDi33NR" +
            "pJm9UYeTEFI9UZiMEfR5gc+Qq87PpV7BcXiuAFrwET30ey+96q9zlN/7q5sCp/bSnX0ZryfyzNFfRMUzJBtGf9YfQRNHqwRYNf6l3JSLumfwFYw6ggCY11Jp" +
            "yLIw5bIYfdroLw2zDrCOL/8TdUBvzuNAuy+IcIPfHoZ2D++R0Quv8CoWRKhwGTiBRimM4TvdZmMrbBYpe/pORwo4mLrtg5H5Ip6FW/yzUGm2v+V7lPNFJerw" +
            "lOqY8noyJSCRTkVJhkESOZKIBAISTvKSJrIhJqkIR01w6WdoIkKmFakR0qthaoRMlG/pCCZ5iXw6q7ouu9d3bzg+VUeAcTz9RuUl8v0E9X4C/Qbykpq8Cklz" +
            "MGQs3uWkdxC/4zyl1ePrqf3W50r6aYuMfB+L3HGCaVcb+eWRNHkxzxejk9kbXKjCxgLmNIPNRkUKCXf3crqs52+SMfKRpZmnas/rqBH6oq5xknwIknzYjdok" +
            "G3bHdXr1euq3jCcBdL5js12wPV7lJXIhIMXeEMNTg5glk5BZkruwXMn/IZYJYT2fi3CK73Zqc4pXhHza13Cho9YPIL8xtNyFFf89DoTNE/rH4IERDG4olRdi" +
            "cAr9C+8cDJRkAh9jZuDUJ4f3caVGrwQKQ3rpsXp9z5lv8ECbGdO63+C5VZK8XSXdLCqSsftNPszVInfp94VcLKn2ckTy6V7naLCyAk7JC7XvI0V318d1vLeS" +
            "Lyk7n/yFEoqyxPd9YbpkSlazIJMZqRIUcOzRtqqWhhota1NqTfZW4PgGoAXXSz8jrd0PcRn2806962e/1DKm7OETEg+QaL3iRP6A17mxy80KnvSbsOIecIy3" +
            "IHjQYW9DsNUx34Hgd471LgQPOfwjCPodMQjBw449Pfmqvs1xZkCw3XFnQ7DDic1NVrK0I4xzaz2d+yW6DEGNxUDI6KaVG/K1MWqF7GyScVWzAl08Kdq7j8ef" +
            "E8qhdMkKHwkXewz16c4g0BYjMYrCPO5EpeacyM3TZRIxU95CuhbQD7yXE9GRiYCN0HUnqoS4om79Ij6lilBplWWgYhyKKmQhNpY33hN9KdZH0jkH1Yo9O4i7" +
            "kHW85yTxJg7Lc7rHo0zPcynOPbd7PErz/OGIKdmaQ2K2wts8OFIoBrBVk3diUnR6Y0/ci+Ua4XSOFybA30T4O3Nco9n9Nioin8+Pd2PPxyvknAtgSt93jcUQ" +
            "/MNlS5K4TMy1SWQYWOshuM/hmyG43xGPJHHt2I8mcdE4jyVx0bg7kwjPYmUI7nDiT0HwiFN3CII/8PpnIHjUaXgWgi1G4nASgV3jEQgec5qeg2Cnk3wegsed" +
            "5pcheMJpeRWC3zsj3oTgSeeYtyHY5Yyc0QxNco69vLmGCJXknsm7UIoHQ4b6PgORldljlgtfL61bGmrJqztWTFqo/v3AdK8HHKK+0XqYUvh62deqgURjSDaj" +
            "VjZzSDYzkg3Jh9wMu5idYetS9KisVIlZjplK8vrpYmv3dq7kugqrxtxooZFbzIpKhF1EETblUuOxIxCCluTV6QCAiiUSppVqyNJKNURp0RFUmla21LQKtnfA" +
            "Ukd8PWUomSkKhZY2fQtnYx+R3NJDSlIlMJmgywMBmejVrPOwVClfksJcTgJRHBJiuhd2Rt7o8qSRnHhk6lAb/Obs5EqyqMpQ4lyoUzHpPXmpi7/ZbM+Kwq0e" +
            "B+JRUOWiVUQkHqsWg+VIpObZKEujhuVWQ6wtuxo6B+kOydhUstPuJ7vRZDdIjkWTYzJZyfWw8rgXl5PuxdP3OiTjl5p7t8F4xrO3Qe5b8anjVmZg/rrcGlgu" +
            "a2DZiGLhTYJd2sZpPfWpE6b0NGS+l/n+yqk9CZyXxkSnrjlePHeh11iFdDR5TRLpOEnXvMYUW49D6jUmLPxN6X1TepJe0mtYMaWn2WsCANRMQK3Ja+6eAECw" +
            "qZD1pF/izA/q4/Qi0Z2l37NwJJu6kH9YRA5eo+TgTetpga/mGV5LUlD+FsCLIQWAdP1oSGjB+jOn4YrKnD+1Z4TXROC58A73RiSpBop7I7rf4Ymf4zoMFw80" +
            "H5bE+UOrPEZWeYyq8pjKKo+prHJkpMqR0SpHQpXbGqGWWMvmjwa9OoTUNBp1aEcC8QkpBiOVdCgJH7snQCrUVU8V13n1UDHMAVcIE41QhQ9UUiv26itdp/bN" +
            "7jnWO7ZY+CNHmEQbtw6IL4Ack3H1H4tszVsYVHkc9vtxFOVkb2GQQD0cKRuIHaiPdhQ6Q/WPgvdxpUPiL4rjvOPIIAGLPS51QjsWB4fND00rNnKz9TG4VZX2" +
            "uC84UTjW8ZJ/EmgMoG0JYUkGeY0azscdAMDkGGUusoOHAC97ncWqE9v9RASPtfguAKkJ6wRgTd+icsUoVXiVEkXQPHyjrF900qjwP9g27AfbeEWXqq9B0gFp" +
            "rxSMJ3+sEFATb6KI+F6MIKCKIJTDaAWEQFCtFSCbFa4SJ7dskMqasEwn13Kvl9IGFJE0s8dM/D+q3jPLn56pdOoV+cQjTVEu76U1kQioNGk9JAIKLRIn6ixo" +
            "qlDjKUKdRnm5h8h+Qx9jssb/HBxEg9zhvfr9iVXjzzJ8WIXbVLidd1onfe+H2kL7p2v09br2D75TX2tsMLQP+O8MMoL/kBfZy+ZrpvacKSTu/RQZH78rqYvt" +
            "ZA5f5HQh43tcgz30PqcLGX9kmG7sy6FtyRvEcXvTMfY2lyTqUg7MGYtl/z5vPLLKSK/BjsqhbcZ7VbYZkzQSNOQ/09osGQv6WCTX0pcbgQNPI0xQ4jjYXrej" +
            "fwT/ChQj/S6dINmZwoimvhekKlLvDFwpsO4s5MWEhI8ltYjVJeqhSQUvHNUDr9gqjrZF6fcd35FYQ7QdPKjK6g/IQbNliVIfTp4bzcyg0dClyjYzaHONxH/U" +
            "SvzAT4TR+dCJSmH8hPRHKlleIVWZDGMpwuJErdaIWq0RtVoj0oN+Yu0L7WFe9RMPs+eZlhELBYly9jDN6NSuFCibXCRo3TFU31xqoXv3q4QmTta6kMLdTGtm" +
            "ulsNhcdEBFSBs3Ak8dMzyE1i1KBwhusPEFkcFqUL2fACCJkB7Rlgcqs/ft8fxpnoyd4N07aEZuMyIagHl4wqOfKCyl9jfFwBa4xhCqAXVMDMIb2b6dca9mdm" +
            "UF+/UZ293xiSvT8ofdaQ0mcNLX2WX3qtgwxdd4+6nt0Mc21cDXM9RlsskINxgWW7sbuGGFdc6hpkYsHmtyBbyVzQgoY41kIIZrt8UUvt28V7TFJ3wVsmnaIn" +
            "dzCi8xLBQzf/lwpAPi4VuuRAj0AfNuX0dFQVXWN44jyDHJYfh1QrXtGN93/NFvhMV3SXs7MF24aXpJotNxGXKY9LcaNeeykGlhPKJLBX2iz44tLzojYLDKly" +
            "gmyKyfLvPjMUbcHSm4j7GY4/phAsvFOxXs2xQ3gs6ICz1ky0jtVT1+k3ISsJJ6JTWyJC8SnsM7NTu0ag/VQ3dm4Nde6FIdhOtHPtQzuXre5cbWt5BUqbwnh6" +
            "jrpAZZ28XGBot1bX7lY7dGuxvgy9nbzLanVrjOahbPgvnzRbShlmUN6PE574Cof7ojLeC45tQzLBh7GOUOXI0z4/XfiFVuI+Zwe4T0YKnwPMZ8zctu7ja9s4" +
            "DEVztg8Oqiqwvk7jmz/IaZnl+h363br2b6ac7fstYvMuFXS2S3/QPfYI3+T/OTrItxg6iTmMx2HDXeGyJyGY55q7WvAuYWs3BEXB97TQLb97IZjv2kUIFrhO" +
            "CYKFrluG4Eo3dgiCRW78MARXuXVHILjarT8KwWK34QUIlriJlyC4xm38KwRL3aZXIFjmJl/HitzmN1qUkGWgjCKWUmH81B6zVJgwtQeo/IlTe4D+PxNZXCSk" +
            "WtFHlvCekI/IouKeQGOIHnf0137VEyuPjmVOyy4wjTJdIgwv0da/jCKSPM/8yHMzuRUdLmSPl724B3nb1c3AywTeDHytwJuBy57tOZD1mBXZ6wSD71IQ6ZLf" +
            "1Xl1dLVwPSRdAGFDmaRyGnyHoidZOXzdsNyzlgNl6gFtWp9A2ZPt1UMaEEgJcj8AWaAHjdiZPq8RsjYhCRbJ2ghZmyirjaWZkAWoVD8LFgCZkl6dnwVKa8ZR" +
            "6vPQaUGL1+JnbZZZW2RW6pwaCwf7hH0sKxnSj/HqvY/o2L2Ods82t1qGRHuoNO0SI7qTWqffKIK7s0Jka1wUQkSRrfyN4s4ItnVYV16BpQkWvJ1LBQZWWRVo" +
            "1drQKivwAtInwkv9DB8bmiHUO9xkC0SF4tphZT4m8VCbGuwkpkQb7MgGq8vWAz0wFw0I8az5WuA2mYVNwagIpfkusWHlncKuvLIASTM3uCDD6ZdOoalnM2TP" +
            "oMV+w1egl4vlwgiT9db8fJFdKRg1OYaueh1VaiwAJtLpc39wS4ANgGMAAEcwIjAcKN6vJarq1DMvspfhDI9dT8DkUYEXt98AsORGgQC3Cl+7SaC5zc1CswHU" +
            "PMU0R2i/FXhrO5AUMaH1MhZreqJC5Si/VZD9IIT5/1P4dv4hgd7fZextkX+Lol2QqXurqI1UQsf1xHeo4/n7A3DrEw0IwZX5NZS4V+T7RSC+KCJ8jZSE3/bL" +
            "UwFKQoPTNTBM9wuyXe66T+RibeNievd9ousBMUnrfkB0GvHTvqodYt+bqc/RtX81YCh0oe0RiNIWkFT6L+zqd3HvHHL1e0YAyuMaD4xAOoe4XK+L7OtCyx8R" +
            "S9HBUH6Hnn9QLE99NU4KBg9gC6YcyD0nss/JTEotj16U5ALOHxXTBrqOiPbuI6LrKARHRW6eKGfnCSS2LkT95tl60IgnXX07NOJebjw2As2d2c4RxcKDBrEs" +
            "lMsoh7iuR/Vgi0DhbVB4afoYZefTis4cBnmZRH2wa6HaNqgW114Z74wdQDuTlLleij+QHmzcRbjTRTgiEncquVoJWlB29X0Q7HON/SNktwANUDeTBKOxadq0" +
            "/cWlTV8lhusB6ZLiAVHynehIpT8yOiF9VIG+w/cn4KjeZpRkoWguXUSPmjBvuVmiY5bAyet6EGV33Q+K3MMC8mUfFrrfhnooRPUb2j2ZBzjf8iFYhFSQQ6U4" +
            "Mu8N4EVIuQaqo4jK5e+Tm06i0gpwqESUlsoVzCREuJj5S1bJeIfVwJF6dUpdlq5D79R/MUufizpzqyShVSQ9f1ibrFP7CeOxxB4jxItWE2Tf5Q7xAicBvNxK" +
            "ZSXjb5+GMH0oaqMuyqCbRSQktVQmfOHr1SH97evCrYrS30JCWKkLF7lpRYFUBUNtgqE4cF2a1JSrRCntSpQSM35eZfTvxbQl6CUnhTJfPC4ZTJgih75tmvLO" +
            "EL2zqOUswERr+nIjhFz/xRbjXkPbY9kS8VpDcKAsSLy+D2Blm7ZOkF7TfkG2iQL1mtYLvMfypxbMyMwhM7J7qF++WjMiPVBGXU5WmFWj2CDE2g26elOabuPk" +
            "NE9QuKiFYnhfEdLypYbHKKtTGiA0lHaNKZeo+2MqD2MouOV3UpGzN3L/p7ojyPCRXLz0s21s7XEEnP6Cl/RXdG1AWNFBBBwWB/EAHTgH6cC5WABuv41u9Xy2" +
            "eldOu0RXYLMX93Qg9Kbr4eW5LxcoU0j4KPQ7MNt3+WfKvUtdZkgCVqPeKM7ehT2lUVvPItxLSzJV1EURhU1CAgHJPSSqdCrTlBoBL9whgHzO3ynS6930Nfxb" +
            "RnpEx2ZhkOcauRHSK1kSPawO+hd5ydt6LqPyspcJPdFGxc2hhI45QofKQhNydamu41OPc9WVkAJySVSm2fXt4jEpNxfLcTvmCv3kaQSGZYrAlKaPb8hNqLka" +
            "vvepKMI6ojpEMVqT7rpIgjpueugOgG3+fpN3q28TbBoakue2V6Zvx/Q66ideeZS7QijMSZ8mjwN4jIePddOyVwgj8a4ebTOU2kgY+3GpkeMazemNZAQOBS6l" +
            "ljSiE7FUW+qk4B2N5e1G4MCNDL8rL7+cmHI3RqJnQrQpI4ujhPEpcqOCt2Sqh4kpc7nKay5XVdV0U3e+P1U0I6SgJI21oc5NQZ0JrDManZg6fUOTP82JitIr" +
            "yMuIJhcZoSNaSJpcjdIPPQSfyl2OlePr+uzlwqicrMbsNsHUs2i+wG8tAPwm2ipJOrzVB0kfwMRVvuQlTQFUSfaTqXpSfo53gauvsOam7N91Q7kmlNV+0V93" +
            "GJPqTo4U58hV0YZzXw2ukH4+44PBTuNlc8A6ZGl3i1etu/h9XLtHJJ8H2NOmwcmJCimrJeV8SwTbvVWg72qAUIAf3CbQuBzQY4eglduprRVaDAbykNDibdoz" +
            "QqtrQ42q+kb0vdcwBnnpgGsDSGuETBsE3v8HIC0ptJ8z3Y09DYjGXoVp7jf2Ap55wNgrjcC7Bwz/zVPGXvKsg++fpudngnfPUuofgvgfKX44KOUIxf8k8PfP" +
            "ws81yP2n6UHajODpPsp9P/0+IPZ+R9sLhyj8nbAXF8VRI3vU0HKfzn5ay/+L0nvJIzKGIOJEQGJOyqeyJ6IN0y9c3XFnQBe7bmepYy+6nXWtZ6njLlrPujaw" +
            "3EccCPYTUzzFMz9M6e3t4z7i9kUbWNdGlj7gXLSRdW1i6QHnok2sazNDDdIUS5mTzIs2s647WG63Pm63rl10B+uaL3JjMyPwP2R5kf5r48baF80XXQtEepN7" +
            "0QLE6o5FNTXt2z//ce+vv/OzX/X+stDd0/sfv5w8rfeX2unw4v8DtBYP7w==";

        private static readonly object FileLock = new object();

        public static void EnsureDriverSwfAndOverride()
        {
            lock (FileLock)
            {
                string modsDir = Path.Combine(Application.StartupPath, "Mods");
                string genDir = Path.Combine(modsDir, "generated");
                string cfgPath = Path.Combine(modsDir, "overrides.cfg");
                string swfPath = Path.Combine(genDir, DriverSwfKey);
                string legacySwfPath = Path.Combine(genDir, LegacyDriverSwfKey);

                Directory.CreateDirectory(modsDir);
                Directory.CreateDirectory(genDir);

                if (File.Exists(legacySwfPath))
                {
                    try { File.Delete(legacySwfPath); } catch { }
                }

                byte[] swfBytes = Convert.FromBase64String(DriverSwfBase64);
                bool needWriteSwf = !File.Exists(swfPath);
                if (!needWriteSwf)
                {
                    try
                    {
                        byte[] existing = File.ReadAllBytes(swfPath);
                        if (existing.Length != swfBytes.Length || !existing.SequenceEqual(swfBytes))
                            needWriteSwf = true;
                    }
                    catch
                    {
                        needWriteSwf = true;
                    }
                }

                if (needWriteSwf)
                    File.WriteAllBytes(swfPath, swfBytes);

                bool enabledPresent = false;
                bool overridePresent = false;
                var lines = new List<string>();
                if (File.Exists(cfgPath))
                    lines.AddRange(File.ReadAllLines(cfgPath));

                var cleaned = new List<string>(lines.Count + 2);
                for (int i = 0; i < lines.Count; i++)
                {
                    string trim = lines[i].Trim();
                    if (trim.StartsWith(LegacyDriverSwfKey + "=", StringComparison.OrdinalIgnoreCase))
                        continue;

                    if (trim.StartsWith("enabled=", StringComparison.OrdinalIgnoreCase))
                    {
                        enabledPresent = true;
                        cleaned.Add(trim.Equals("enabled=1", StringComparison.OrdinalIgnoreCase) ? lines[i] : "enabled=1");
                    }
                    else if (trim.StartsWith(DriverSwfKey + "=", StringComparison.OrdinalIgnoreCase))
                    {
                        overridePresent = true;
                        cleaned.Add(DriverSwfKey + "=" + swfPath);
                    }
                    else
                    {
                        cleaned.Add(lines[i]);
                    }
                }

                if (!enabledPresent) cleaned.Insert(0, "enabled=1");
                if (!overridePresent) cleaned.Add(DriverSwfKey + "=" + swfPath);

                File.WriteAllLines(cfgPath, cleaned, new UTF8Encoding(false));
            }
        }
    }
}
