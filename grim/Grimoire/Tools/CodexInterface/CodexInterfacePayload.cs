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

        // Compiled CodexInterfaceDriver.as (31828 bytes)
        private const string DriverSwfBase64 =
            "Q1dTD0AFAQB4nJy9B3xUxdo/fs6ctmc3ZVOIildvrjcGjVGKt+sVQ0jhSggSEL3vi8nJ7tlkL9vu7ibAfRuiiIjYxa6A2MAOVuxdsZCAYBfshaIi2JD8vs/M" +
            "2ZaEcP//fPiemXmmzzzzzPPMzOpsyWyTpGH/LUknytL4IpckSU+USpos0V9t1G/PnhBJ2vGA5bPHx4PddlzySsdJY79dt5Utf3z2vW/fIb8w7xe5767NxkW9" +
            "n8uL7n7d+Py8m4yrvr6NXXh5RV9fn3H5ivE39PQZuz9bZ9z283L9qd2btEWP3iE/+sByve+La413v+kzzr/F/+a8K42VG1foD77yv4/u+Fx/++UL5a/em7Nn" +
            "/g75yvXXGPd9/LRx/gNXySsv/oLdufBhdcvFzxiXXvc7FN9XKPmPSi5/Mrn4qupr72ub+2qf8eqKPuO9td/rN51/p3LBQw/J1z4QuuiGE++6Y7n+7HmXsLXf" +
            "79DmbplnXPXxbeyGR2dfsnz8I999Lh8yfO7cq4yrf6Dy2njXpS1jX32F/vaOnf/VqQ8dPv+rsddcTX8vOe4XjvvwWIo89aH3nfDtY/+r9K6Grf9a44R/HHs8" +
            "//tqrCj3B6fcbU5YPVm4xSdv49X0jA3wvz1j//lX9+abYtud8p4de/R/XvT07qNeGcud/9w5lmL/6n7Bid/oxG9z2rNj7IoYFZDqh/dkUe4Opz3KyYKunizC" +
            "u5z2/Mahv+uED3fat97pj+yEJUnUu8Kp//Kxe46iBnzutOuzsaI/Tzn5tjrlfeekP2cs795fv3Tovz1ZtPs1p91POu086GSR/5vU+D4h0l8o2jHqLKc9P/yf" +
            "cL92xu09p/57x279F1X4slPPXmc8UvMgOeNyuOOWOi5zxuUwp/7fOO5vnfGpdMKHOOlGCvrEUU7+Xznh0U78oU47xzjxZYKe+A+nnN1jn9nNB9Bp99axNEql" +
            "d30/tpF34Edn3L4by53SPc58p+bpL075J5689/Zvepva25zx2+D08zsnnXSymJ8Hx04RA+6M16tjL/SUDrbgjZapNQ11rdMdt9HVPO5vrafUndHiikXjybgV" +
            "TOpJK95hJ/XEzGAolFB9nVZSDduRLrUjGvKrVty22OyYm7JNrBlXN7HFNTmVcarI2CIy1lLGJsrYgIz5TVasfGT55JA1x44n9NMnl4+z4pI+qSvcbsfVJivZ" +
            "qQQjSSUcjKhd3GPNdo8P+pLBaMSKz/EEQlai87iuZDCUMFuj8WDH+GAiJnxT7dnJvNYkvvXRSLIl2OHhgYl2hPtDUZ8VmhzsjibNKbYvaUU6QrZbFNdhR8Pe" +
            "VtHdhs5oIkkJvK3ByD/g2v6WWDyYtBN5rXwk6uNW2E4UttJ4NEYxkuOiXRF/Xqs/bnU0WhF/yE6ord3BhNYaDQRO598zlNaEzwAt2B6y88LRroRdF7Hg9+fz" +
            "QG1nMOSP25HSZHxOTTJp+TonhMO2P2gl7dAcb6uF3nfbLUFqcTIa0RJJq8P2Wn5/XbcdSU4MJpJ2xI5rPJQnemSTP1FQM3583fjWqc2tfJILopEav9/2T422" +
            "UAn5rb5Ax9ROO2w3gT+U6dHpxrhoNGRbET1moZOJkloKNHb5BcccZyUqRv+mM5mM/WXkSMsfbbeP80XDI2tajh85ZtSoP4xs7wqGksHIQaIFfswL5vgvTdHu" +
            "oF0bCsZKc+liUCtyieOF29xOA1+LWbSC6NmvcxNxRhZjIhIeOkQhv8oej7/wIaJ4K+nrtOPMHq13RSfH7QCzx+gig9nagfmdEo0m8+J2IhrCwCejcbuktbUj" +
            "HgynRqR5FtpVnEsbZ1tJFzhoajBsx/XWxCDZptiWf45sO5OUmIOZCxfVxGKhoM8iDh8fDaPHWi2iE/k5vcrP6VW+rysep67w9GoDWpzfaSXG24FgJEgF5aMd" +
            "mZAaR3cKfCErGE5zkQv8w/muAOwUT3KOmBiNxvIw9+mSFTseV7ujQX9J3A6D13MYLg/F+xucwdJFNo9IxwtmdhyrzkokaWCaEkV8xUxEuIbPXVPCXXf6hKmt" +
            "9VNqmuo80Ujd7GCSry1tVjQe8nsiXeHUunCjN9xfkywbnEUKaqOhaHxq3IokAtF42EymfAW+nAh5tjxHmxX0Jzv1TjvY0QnpBqlgny6cMzQrFOu0GAY4bvub" +
            "usDOmBo7XtgRt+1IJlzQHuqys6J5rkzYRObmQCBhJz08o/C7KZND5hmE3whg1ZAk9EUjYAIWms1Cc0x0mIuVhCsRsWLUZ5rRiWkRpmEywzEtTmn0lmQcs+r1" +
            "24lkPDpnPOTQRBKuesiOdCQ7Pa0pgT6uIz/tn4IcmRBEcKIgHWqMTZ2dzASbcoMtFPSmgxO7x1n+Drsgi4D4wqzCSJgWZpWWG27h4aJMeiyRKXwdCnk8jsQ4" +
            "91GTU35qcJ7j583NTwdE8U7IKczDea/etv00BuSfEIl1JRuDSaOVtrRxHUYr7WrjOrTW2bFxHaWcb2udPFTCKfac4jSRZybqsJx0YsamBZVJ1iRRI5+r07P8" +
            "Z5i0S9UH7ZDf2XtoiyqEpCFpUYPdBRyNzYWK5XIBu0+ww80zgX2tpGZjn/S7+ZenVQP4qongv2y1HT3Qg0kL0qTIbwcsMGQmYz54LRNSY12JTjXSFQqZaDMJ" +
            "CtvvSUYnRmfZ8VorYavJeJctj9YCVihhy6O0YAJ9kqs1rL1gUquJx6056j+iwciwXPnm7Gou6AZ+2ks8tMU4xINyk6Y3HgPc7YvG/QZlAiuX5qar8fkgV3gk" +
            "dAQ3FShI/apu6eLKDa/R8R88aIqaEJg5kwjBfjWOQ2PsOK9JePvV1BhrSc4J2UYdxLwFQUUJHVq/lM0xyxdMzuEpHH+/USDWqSFhwDfjdKhsYKoma3ZjXioR" +
            "BYYPUlJXMlpv+W1vujCH0K/Wls7orMbYZIg5PhCpUL8SSZBMi0Btmmn7eYnZhOEDS0ypf/2HHVFCIRwkQqiIZQMjqPWDkEmNHIRMiuUg5BpwTelA8umxQ3KJ" +
            "tJAcLi2kjmaFywamnIQ9ytVid0Tt8mkT8lLpiXrowMQtWJjj7VDSKkolTFMGKXoc+pEukQIHD1JiJ3SvWQXp4nhw2MB0cDypRPAPUhuNcbo2Chw0eGcT+dmd" +
            "TPTTaWoTU+xuof52QEJDULqFVCT6Yf3TpnfiRG2iuxhKQ8LOIZXNIrUwQyJdFZLRExQtJIEh/3dZwo4HIeb+lZuX2e1ukhPQCgKk8c+yEs4sujMClnUFmd2V" +
            "3xogVaMWEhubb54FUTunHtIQbczngZQozk/MifjSW2pZV8wPpXwi1JfJWVtnSYY8NbU9DcvQWrLMhgz19BhSFWTC1L1DRHB82pSYHE1wDS6hwzKKB2dj37et" +
            "OMQxtHUzBKnNxY7ZbmPo61FLPqZh1hTah2h7MuyIn6hs8oQiH0YmaTfELX/QJt6anZfyT50Ts/WJEybV1UzJC5FOZEe4NlXES02lonJ00u2mRnWqeGrUxeui" +
            "3dVvxWc6mbRAKBqNq2ErMVMDa8ZsNULLJRiBlhnx2QZURnt2c4C1d6hh37gGjU+D3s7lrOx3+5AZ9hbkshGL292nBRMmuVwoyu162Ec7elHYthJdcVvsty1W" +
            "wHaHfan58Ga8Yi48YV/a9M2DBRdJRRdTQKRJkfKJlE7NGiezpsmsZbIBxYqverhcNy9xWkCtqYnZ8ST8edA0QxiNJnQ9kRdMTItQz/018SRlmwgLJGTSZi+G" +
            "Kc6Vz/ZoMhkN68IWcqc08pqkN46hh5Ydn+CYoK6OuBXrDPoSRTTofO9M7WduotQG4+AMnfZFO+7MdTNsNmjKtOmbQWiX4+PRWMJDPmzNieTpk91pf0Ne2jvF" +
            "jmXS1E42sUSTcybSqLeTlknDAAOyPo7FUSZWSsTXiaXlTy9FV3hOTbcFBcwFXraQNWBE2/8xHn4Nq7hxsot/sYVRsIkHm1LBFh5soWBBayIMw6ITGh3ZRqlg" +
            "U26wRQSNWkiZBOyezPBgdSnlI8tZ+VHsyKNVGnkqms8DVlE0YpdAgnQ4DFAbiibscclIWXuyH0vwGCVWc5oRifloqRhhLEeMMrlTod67mqKRJis2Ybwe42ca" +
            "sCiJrMQi4VKnkVNTqilvOfEYLfYWbv5xluQSAg32UID2OPiLyE8bG+1iNRH/6bF8aGH2rJQYZBFfXsRXa0WguhHNjPgagyTl5rgjPkpARFfER+ZtcLYe8REj" +
            "GHBmJ8c1IEkLhAORWDLEkvhC57PbO7T2BOhGexPaYc12t2O/jGMhhUKe9kxVzObmCGfWCbSg3e1dYOQI1ZrflbBJdtV2xRPRuLuJH3aQ2ehuap7WUtc6vnn6" +
            "pNJoJK1GT0bPa6GxzjSnNE+c2Np8Wt2UwqxoYmKXiJk2tSA7oourtJk2MPtfJe0QL7WpcxlH6fBFw0hu51RIUgsmLV852XRHvqcVess3049VU5QxGeqjPnTI" +
            "X5hlRFBdpQGiC8M2XaLGjY68aAy2YwJqcDI+R+Pp8tDwFpuEBUS70ymqjzqbnxXsIk3VCfBqmB3Q2mk2mE07t2NPT7QjxT7aySZhl7P5pILkZIX2x6Wnbvlo" +
            "WyIHtrPiiyQhTYnVjLDv9MmIcYV9WPuUJOwjtnPRCR/Z+iolIIv0dGGqzbJCM8GPfOfhe2RBgrxpw8aw+OpPKLGmWi1GQtDNE0zmO4GzehIsGWTJDiU5J+bm" +
            "ugPfX4mrsmydGtrlvSS3hJZTz01l52DEsZtLHGHHzwPq/EHa2hxWawIzgZeIyNmwCUPoElHTJudnRUyLmbwNxL9qyA4k80n+zab046OzIh6RZ3pjXd3EQh4z" +
            "vdO2Qy10ZIBwQzwY435Kq7RHZ6tQeWJayGq3Q2ocrWLl5fKRqSMbwZUq7aQ6P/w73cvrbqFTGN6a0wX9jP70MwoyhOZA4PTc4BkHY+3H0ueGkzFoVgc/VNL4" +
            "2UZhJjVvrCcTnp7lb9T8pJsqVnuin+5Wk6u76a0WKXgl/RORMghB6LOdueAbluPHdt5lhdwJzvqkmGlcBJvpM8LCfgd0RQPO+g7LPZMcmRt0tdpC4TNaY1bE" +
            "DiXcwiU29rSSbKejz6Sd39puRWZiCaJLvplY3mDKrjDlHDeHdjhvFoXrvI7tnybCKM9vpW2yNpSotdDU/NZ4dNYEEHj5ha0Y8wjVKtQ+d2sw0i28+WkvRZsU" +
            "mhbE/pEfilp+ccADgZ2fsLrtdMjkejIZ1HngWhoSXkAh6abYicO1Ca4ke8nEj3Z0hFKny79CXmi+nVBmx3EBncC6RYEY7VnQbNHEydFYV4y2Kzf4OhkRgph7" +
            "ueAVvq6kVyyyyTSWvINFCdhRosypaFYyGPN0Bv224zdpzieHkM5LPmwHHXZcpC4M08xOwMY3gY+Plw4RhSy0/UQuCSZQYSCYdNpJHSkLcLkOST9uDte/Wrra" +
            "oVOVxhztOLuCUq6U1ELog20mRAJRkielzlGuU2YDtjg7fnAw0cAP0E4TB/Pj5rTYySR0nGHBxGQ72Z9aSufbfnFvIVoIJvCKDSMzMMOw4LkSNskipnUqLOZq" +
            "uxMQypHJdZCWUJQaJ4rOji4gdnAoaEyRxa8F4JvgaNLeNMU5ER1GB7Z0GppTjtDRHBLvUjAUTM5xp1Xo2SXIG+1K5uQqolNn6D2ZfnmpB5GuGFiJExPeYCKz" +
            "HGjiiiHWJvAVgQnia8J/qKMSZxImiF358VGKNzNxpEQFJmGrs/2lMCJmdsUycZD89uEpW8lZVVnV02otIX6eEp2VmBBJHwsfRCskN10zpSkQ/Dwh0s07V0B3" +
            "Qzw4GSIwUUhqBAJUTDwaShQGE1Ot9okkz6d3QlEv9ttJ9ErMMGIm+GeX8tPZjiAWrMM3oBf4aDmlkxXxoNARwMBYWd6ONJuBAD4r9M3BOGdK8EZhjXRPjcbg" +
            "52szjxNOreOBIh7gJ/ewumn3KeYUPgOp1VyUQ6JV7c2lYHWLcniTeB6hTQhW5+nsRKmjRmH+kdCRL0UxYjlqodUuZDtf71QSX4vgrlI7QnyWWrWCXiSIos+N" +
            "mOrEQQ43ODOSSDGCYx+nJqrQ4ctU2DVu6qTWlgl/r8sfX1dfM23i1NbJE6bWNuZNnlJ32oS66a0NE5unF4yva6ltbaqZckrdlNaWU3OC40/NnzDptNapNeNa" +
            "a8+onViXR6GGKTXjW5umnl412LXpSJhqWCL2yBxxPXTSHFl+9JBJs6+cjhkyZe5tTuWQadPbx+ghkw12+zh0I3IvFIdOm3vNNPQwZO9y1UOXmrsFHjt04n77" +
            "458PMBf73zwPMOHZO+uIA/Q0teiGnsL0nnzkv5GsKzn0OPTfzY8bujf9t/qjhkyepQcM3aW0kuBqcA43hm51f1ViaMbop2cMXXR/JWTUkKkH0VCOP2DxA9WX" +
            "oRfjYLrN0DkGU3yGzjGYVvT7A3R9cJVpzAFyDaJPDd20wZStoeewvyY2dJMGVdNGHkDi9tfhhubvtIJ3oEkYqP0NLUlzVcOhF+8AvXHoQeyvVA49iINqnEMv" +
            "hcHV0aFlZEZXHXpdDqLIDj04A7TcA4jNfirw0Kn768dDM9dA5flPQ7dl/5r1v7WrDap2D82og+nkJ/wbS3J/CvvQkzmINv+7A2oCg6j6B9CicuyAAy27bCNh" +
            "6N2nnwUxdOJ+5sXQjDLQ9hh61gYzTA6kWWZbLUOvoAEmzdBror+9M/S49DOGhi66v6V0IAUzY0YN3cMBNlY+3PaoFRev74aerIHm2L9RWbat9m/0OcuQ+zdS" +
            "Z1l5B9jtBpiAQ/PZYPbh0J0dYDweWP3LtiyHbs5gZufQzRlgkw4tbvZjsA69tHKt2aG5v5+pyxLRvJZOi56WiXeK4hQ8YvM3h9y8PJhOYn1UZmuU60ytMbEX" +
            "qnQRZzhHo4cMViu97RyVd0wFP2oVp8aBUFei06CXg6gwLxCN++wpNrc6zVDQMVFdqed9Rc4xMBU9LUiU4hxKzntJQeJvIXNJ/MnAwTkk2s0dbspNy0+a5W45" +
            "ofijYYPebNaGEi5qLqku3k4rkfNY0VM3aSoMfv7Y0BUgFRb7nod7MMLwazEy2OQgSySVWCTEgkEtSEOv8+PasBlNaaHyP+SZcpjZozS7BXuUQffNyKnxg2ad" +
            "Hkj5bM1HrTMi0MBPs0JKezKiddL9TT6N1xSuZ6OkQnGmLBR2aAjDMJGnYh0EA0Hbz1mXzp4946zITEepKZk4uZ5vpZTcoeWnaZHumlMLUiHKlRVs6YzGak5N" +
            "52+y4x18Y6451fSl9lfNb8eSnXJE85GtYvhCvH5mdxfS1UL2jUI4ONuOm6QgttAIalye6MEEVarSA2ojKi6f9c5oCJ016T0Afw6gh+lCslsJ+mebGJbJ/NVo" +
            "nhjcRp5Wtbqbas2Y7QTJNxEKr/CNh0pdH3HBVxeP10cMigxGZrq4Cg0Dhg8wJedrhu7ZklBUxBn8LCuSFNaLi7yNdijMPbVolkEeqL0eZ8WQ2l4Is0WEYK0g" +
            "Lt8npkpsdwX05JzMrEb+jjSfLhSE4oaZLciEaKbU9ujs6fRpVOypQY1bZ4WCmx3zDgxSO3FC7SnOzRXdgpqOd9pUZ0XkGJ38uky1a/x+U4woaBoFxyjJ2clC" +
            "h1IOWfaX8uZJ3txwfb1BFvrUYMxFl5PTg8lOBQYpXYsnbLlDiVl+jb+blWfJcT1Cl3EhbUrztEnjTQxWgt/8uf8WpZt6/hLO1xXn70LERQ1/bMBfOdC7iehM" +
            "ezrzzdY4L+nttciVUNunxTrUENjPLd5p8scVfC4QzecCCVwBKxRqt3wzWRCrMEFRWjCBCDeN7kSu7BtBMnRnJzV6kpIwA8F4ghjCdidsNMJPXjUIy16FVA8Z" +
            "/NIn2OFy7F6/Si8VFLQePBtLKOBXFfoX1vZUOV92K3btaLAr1QvvGIwz6o6DEzU6wQK7I2lignDGadxRqQZ3J93WibCNarUEPRvw2JFOsr/C4HeNpzBnoX/l" +
            "lM7NH81wr5Koa2HhIIvZrN1inTbzRZkV16fbViwa0RP84ED2udpjYuV4+OEMKgUH8e7VW93GrODMIMJ5FCdkAdgrFkz6OnW/HaKUYSwVuC5n0/brAasbYRO5" +
            "xVZpYG1ORzHMnkzLdLwdgtrphq9JnBIYzlpw0SpoTIZDrgC9noJH93UloZR6nARE8kSwNWLiaO9z++2Er8UKx0K2FotH221DvIE5Q6WmuRAbxBbXmPKcwewp" +
            "/GKBH+QEouKp8zhXJ4ql8w03vesQK5DZtaYYH3onfOLI9pNOHElvY0/SEuNRp+qzgyFwTsIWPVCpM/Spl+vlJhPZBJ06WS+8LBQrgHVKpwMBG6Pts13+5hh/" +
            "juXu4IIEsxtwt49PnYqY/ijJHsgKEkwUabY3Bv02CAkW9TN/SLH/STsF7ActARGT8KDeRivIXxcVOn6yq+iqPI/evNEyImI60DIzGPGkAnVzMqnGoWvpwFTI" +
            "i6JUgN7LJhLR+BzWOJo1jnIRX5D0Y7WjWe0ok4K1oag1kzWMZg2j2OTRbPIo+S9aghqiJUi+sr8ca4JjhQTyzrIS9IwSwywIeofgCeJfKMdmPLXBYdlMVeya" +
            "bp1P33j23//NfJ1FcTt1tuVIJVpk0Gzcjuxtqh1XRHsS7d5c8NPEu2qbmyZPrJta55rQ3Fo3ZUrzlLwJzdgDMAa0zRe01NVOmzJh6hkirrjFxqoOJudkUuR3" +
            "RejchD9ciMbys36nUAPWOV4P8Ic+zP6dlmiyk5aSiPvkqIKeaRZU7ISBXckHFytlJvUoYs+q+2cMe2dsDu0VCYOmE53PIw5rcQY4PxXgw1uQCglm8aSC4A7T" +
            "6TrWfrSbdQZMOkTlZqbc6eLPk6AM6M6rKuE01bohEzFsk2GawNvkPLoyqEnQ2IxOcM3IppHCrR9ZMmALaapldiOvqZHef2id/PFHe1c7lC092AGxj+H4vZ7g" +
            "Ty+Y/QfDJ15haNA0gknVh23TReKZKlBpKfMQefRZXFyZwmkOBEw+9PFwNM59vDtqBHu5ZhNzu4iY8dDGzJOhBjd5hPTjtKZgwuexZ2PrAPthPpSQP64LNlG6" +
            "4iGdfkMTsV31XRH+uEaLRsACii85O18kIoscIkOz66EoMHuiB6NLfD7ZSnYy+zS1OzEroEDzYfb4Iqv/D3OYPd1wOFOxp4xRqUHuaVMmTrH/2WWjuLBPJa3d" +
            "cH58wBI+1j5G7YSii08orPKRIumsQNgxexyz61n7LNbeycIdhsXf0Z3uuGfosShVrNuh4OxgXINMDvr0hC8eDYVYaKaB/W4mJl4LBtutDsWKx1kiwCJh0lZr" +
            "4nG+FcClpR6j5WOQBwSdE/xKArsgeWn71Ek3nDDeQ6rTBOd5Zvlstw+8Rbp2TVI57rjj3Pxd6SySufwNakSdDSmvWwGYEaeb2MjGBzuCSUyHHdFj/MUZGCTi" +
            "L4bCWRfimx5XT1GEEidAsU4GSOrxR4hC1WNxn0HP91BHQXqKu6B7hgt83BG3U7Zf7mJdY1z8TSOGm3Udz+0Qysc9NJ9ukYOOgTBVYRUYo/FToYKUGRFJUBCT" +
            "RQcGMRVugvaDU+lT58JWQptNrMhHzCpeHgnNL88iRubHbaGQhweE1Zif6Iqh74kENx8LqCmZ04t8K9sy9vp4R8RxH1nahWL0hTFJDwu4bUDR48nuDXaYPsfO" +
            "T+R3onh6/kl1ZoUozjXTnsMPKwpS7/PEgxZ5jPw7+XiGwYrPZtgIkqNYcgxL/k7FbuJX0HX2T1vxYwGeUncGf6LHku1KIB5myYASCCfNSOo4SCVJle93Xuhw" +
            "yUpaCfFCgjeIJdo12oNjRkgcOymQ9twSmuy4VArxnZsfHkFD9s8uxJZSkzWqSiDqM9AV4j81Ce1JmzBp8rSp+ek3ZqRRFZHwLI9GQnPKfeKEgtkR+V+ky9TS" +
            "Ak64oM5wM1Vvr/tnVzCmtUOQxNVJ0aTtmgIVsAsmrftUWrnltEGZLTbU2Pi0hK1ypZ1EjVGHpQU21GvCXVCBXJNs30x63KSOs0NJlX6RpEB8qySpVJJbGu+F" +
            "1jIrGvcrNbNtV4OFyUVOfbzVAUXfoKeRDV0RbUowELIV+NTpncGYMi46S22iV8+T6QeY8bCGSQwE1OlIrcCU5Q+Hp9PP1lwJ55qKJWexZKeKxTzboJ2kPpzU" +
            "+IJSA7WYE4gw8EPKLE8dg0D1Cwb5YGn8q2DO3EKo0NM+NnqUKWQXzRG4YhR9RtNnDH2Op8/v2KzRbNbxbDb+/Y4lfSwRd6OJziGRC4uHvy/jGyI1ThR4Rp5z" +
            "/DAhgvk1ScXnzxI1m8LudHiM4Rf8riTaR+mCtxVwAvO1M/sUxT61jtkt7oZQ6jHgyCxF78T2+Eknkq+cfg711xGjR40o52bMX0f8tp7/jThpiPRHjB51hJP+" +
            "CCf9EScNfow4GLGklb/tdF5d001fMFYsaNAB/VC4OalQkMYHwy1zoFH6D6JfYk2LBLGD1HTFrfRh93DnhJ8/OM2JSZSCGehRXDqKpr2YnmVmEqOmRBHdO6ZJ" +
            "pB8OT01UUxQtihOZ2huHDuB1fiLB01P2EpoIHhKvDIjZvfy6PVUi+lAqTrTSJH6wn1ffXDutpXX8hKbW2qn5ItB8Wuukmqa6oc/U9jMUf/x3bkIGGacDnBAO" +
            "MohDH4kOHOGhTxQHDP/QHdn/3Ax9MNp/4oa+VxlkVg/waKLflA89qoPxgxJt/4fij/oUGOxaV5CU064g3/WYP+4Rr+YpccIjZAX3qxa+On2mTTDCPk5zkzVW" +
            "AzGTTKjUD4OiE9MmqNhJYgpsJpflTKTGjxR0DE1XKMmsiLu1NRFupdhWvZOvRnVS86Q6rWnC1LopbPYoNmcU881hiX8pcfq1EAalhR9dwKCPT9c6rVBguisY" +
            "AVM1WNAUorFGFWbrGfRp1OjB8HSd/6DjdOFMV0kiYz8N6+OCybAVcyVm2XYMHc8XlddH47StM98YdztPQL+OcAWcl+nu9IkciWmwGYRkMj7Hg12VHubwwxKh" +
            "NSWSrpSi5BYl05ke6wyyTp8WjCRq6IeT/DWuPsXuqJsdM8/8z8Qx/w1UKPY4ss/aS7NOVfm00ZSVOXKLi9/MgvJmk6kmJ5046cqkO0iQJ4ons4JIZ6WO7KNf" +
            "enMlpci5Ua1PlZrwRiP1qST86GK4Q0iXI0w2enV0iDixz43mpQwjo6Y52QnTkY6inF+RH8x/wFKfJaSd37Ec6IqrXxsPdMuS24Gh1/z+e/eHf+OyYpCuD31h" +
            "P+i4DP3iY3+D5nFuBGgd5sWCs+0QMgZIMUnMZok5LDabxeIs1sFi7WTBTqYUGv/vUSjJjqQ+k9ZDN63FmsgcjV82OaoHdAZm/91FZ0bEM8wXZD4/JZxkz3KR" +
            "0e6fGo15UrtoPDnH4SpodPRTvWD4cOdqJnd00jc0Q19ZD52X/yhtoh1x8c6jroKUR9Se18pvFMTzgMLW1PWCOIAWPyrnlwV86LkEzI+lw5iKPH+Qd5onymsV" +
            "6g8P0K/44YgOi9nndJr01NvcNKE4mnl+1tRFJ+H+g53nMUROjLPRbFvcQwx9CdWvpn/rfUQ69YHuRvu3cWhG3F8HjCl19EOP8fyxsRXjN2biHjiRfseYz9/l" +
            "dzg5DvyyYj/FDP3qL6cOfUrdpPF1U5QYDA4bBahUnhvWuRUKUj9YcjRLHp8X4f95AfGyQPN1zpzqM+iLSgtag2KAxLmpLsS0/HtvqzAd06+iSjhbpYOc18qC" +
            "iQmRBJ0hOdcZXe1JjHO+3+bPO/mda2LohzqDlzD0COQUTxao8zKAhqWEXz/z1k2mXxY674z7j/XQ96e5RWr8O7S6M0itB7r37t8kJZHsUO36ePggTS4rKzu8" +
            "7MiyP2onHVTmGnuwPFwefvLwmuHjhtcOHz+8rmxK2bSyO+Sy55WyFZp2u6bky0w3XKbbk5dfUOjNZy5D+GTTXXaRy5CZISuGrBpyvsEOMtjBBjvEYMMNdqjB" +
            "fmUohxnyrw253JB/Y8hHGPJvDbXCkCsNeYQhH2XIRxtylSEfY8jVhnysIR9nsJEGG2Ww0YY8xpCPN9jvDPZ7Q/uDwf5kyH825L8Y7MRDZYPVG6zRYBMM+W+G" +
            "fIqhTDLkZoOdahS1GGyqUXyawaYb7AyD/d2Q/9NgMwz5TIO1GqzNYJbB2g3ZZzC/wWyDBQy5w5A7DRY05H8YLGSwsFEcMdSowWIG+6fB4gZLGCxpsC6DdRts" +
            "lsFmG+xfBvsvg/23wf7HYP9rsP8z2Fy06Sxgnmy4zoZ7rmzIC4DzgIWy2S2bs2QzLpvnyIg8XzYTsjmfvIsQfwHcxXAvBC4CLgYuAS4FLgMuB64AlgBXAlcB" +
            "VwPXANcC1wHXAzcANwJLgWXAcuAmYAVwM3ALcCvqug3u7cBK2ZwtmyNlc45szkNjSlbJZpdsjkLUncBdoNwtm/dQM++VzfvIvU82V5O7WjbXkLtGNu8n937g" +
            "AeBBdP8hYC38T8J9Gu4zcJ9Fec8DLwAvA68ArwKvAz3ABmAT8CbwNvAu8D6wBfgQ2AbsBL4BdgG7ge+BH4GfgV+AfcBc8OJZwDnMYPPhngssAM5D+Hy4i4AL" +
            "gMXAhcBFwMXAJcClwGXA5cxQr2DmEkbDzcyrmGxeDVwDXAsauw5lXc+M4hvg3oj0S5m5DHHLgZuAFZTvZsTdAtyKdLfBvZ0ZrlXMMO4B7gXuA1YDa5D/AeAR" +
            "YC3wKPA08AzwLPI9D7wAvIhyXoL7Mujr4L4C91VmvkZ1rYd/M/Am8CHwEfAx8CnSfQlsg3878D3wA/Aj8BPwM7AX8YsVg10IXARcrBjaJXAvxYK+DO7lcK+A" +
            "uwTulXCvAq6G/xrgWuA64HrgBuBGYKliLlcwRjch3QqEbwZuAW5F+DZgJfyrgDuAO4EHgYeAh4HHgKeR5hnFKH0O/hfgfxHuS3BfhrsOeAV4DeHX4a4HehSz" +
            "V5HNDcBGqlc32JuIfhtR78B9F+57wPvABwhvgfuhYr6BpPJH8H8M2ifAp/B/DnwJfIXwNmA7IBvFOzAiOxWj+GtEfQvsAr4DdgN7gO+BH4AfgZ+An4G9wC/A" +
            "PqAPmAvZeBYwDzgbOAeYD5wLLADOAxYC5wOLgAuAxcCFwEXAxcAlwKXAZcDlwBXAEuBK4CrgauAa4FrgOuB64AbgRmApsAxYDtwErABuBm4BbgVuA24HVgKr" +
            "gDuAO4G7gLuBe4B7gfuA1cAa4H7gAeBB4CHgYeARYC3wKPAY8DjwBPAk8BTwNPAM8CzwHPA88ALwIvAS8DKwDngFeBV4DXgdWK8axZ+ohna5ZhjLNWPYTZrB" +
            "bgZu1czbNGZ+q4CLVyHuDu1QrKk74bsLuFszT2HmPJWZa7FFGQ+B9DDwCHCq+TtmhpkZQsa1KOhR0B4DHgcWIu0TcJ8EngKeBp4BngWeA54HXgBeBF5C3pc1" +
            "c6/CzMWog63TzL8xcyFj5ito16vAd4h6De5doO2D/2o05we011ivmT2g9wIbgI0aM5Q3NPMhaupWFN2Doj/UzI8Q9zHijFdB+xR4QjGMz+B+DnwBfAl8BWxD" +
            "+nN0sw9p2QIsg/OAhbq5Hfk/B3YAX1LcItAX64ZxoW5eojPzUuByHfSrgWuAa4ElwFXk143i64DrkWc5wjfAvYmZNyHPCuBm5DPuQll3A/cA9wL3AauBNcBt" +
            "wO3A/cADwIPAQ8DDwCPAWt2ci3LOovof1c0vMUZPy8xcBXc16GuI/oRujoTzFKp+RjcvxvA9i6jngJnMfAspn4f3BeBF4FP08iW4LwOvU+veQi1vA+8A7wLv" +
            "Ae8DHwBbgK3Ah7p5GYqdhzxnA+tUVPcJ6J8DXwBfAl8B24DtwA5gJ/A18A3wLbBLN/fR6H6nm7up1XvQ3O+BH3TzR5T5M9H2It0vwD6gTzffQdvnGWjjOYY5" +
            "32DmrWj7uXDPAxYCiyjuAsMwFgMXAhcBFwOrdPNt5L0QaS4BLgUuAy4HrgCWAFcCVwHXAjcAK4CbgWeJu25FGbcBtwMrqTzDvAT934n6v6E+3GGYMWb+E747" +
            "DXMJYu6iltxjmLuRYg1KaUfU/Yb5LSV+wDC0Bw1zF/kfgv9hw3wESb5G0rVw/cy0aXIN8zEUwh43zO8Rswd4ggp9GtXPxPKC8yzwHPA88ALwIC0xuC8BLwPr" +
            "gFeAV4HXgB8R/xPwA/Az8DpoO+HeB3c90AN8rZm9aMQbwCZgD0ZtM40O+nQVcD31GrS1JD/eMcx3Efco1uh7cN8HPqAmbzHMreR+aJgfkfuxYd6HuC+AL4F5" +
            "4NcZzPwRPfoJ+AH4GdgL/AJ8hSTbKNsOw9xJ4wJ8A3wL7KIRWIFm3gx8B+w2jOI9cL8HfjAM9iPcn4CfDaNor2F+R2P8C+j7DLOPypzrMs9yoYx5LihioJ8N" +
            "9xxgPnAusAA4z2UMW+gyjPOBRcAFwGLgQpf5CdpwkYuZFwOXAKOYORql3QFcihSXIfflwBXACmZ2M3MWM+PMTCB+KeJvBm4BbgVuA24HVrrMVSjpDuBO4G5q" +
            "3SOgrwUeBR4DHgc+IEEG90ngKeBp4BngWeA5l/ko8j4GvAg8D7xAZdKyfAltedll3k7+dfB/4DJfRdxrwOvAeqAHeB/1su2Iv1I3NyK8AeiltryG8ncAu1zm" +
            "G5TmO/h3A3uA713mQ2CI14FNSP8sZm8bgfLtRPxcExq+ac4zke9s0yg5x8RydplvI+1mSrMcae6BcD4X9AXAecBC01xkMvMCyrPSNNcT0zH4l5EKaJrvIO+7" +
            "wHuU/wGX+Rb8bwJPId1KyvOgac5G1Osoaj3Qgyb0AhuAjaZR+oZpyG8BbwPvAO8C7wHvAx8AW4CtwIfAR8DHwCfAp8BnKO87YDewB/gemOvGdIDh3sf0bISU" +
            "WuAGAwELgdfQjqsRf43bKL4W7nXA9cANiLsRWAq8AZVpH8pZBvpy4E2UcRPcFcDNwC3ArcBtwO3ASrf5HoZnrhsyH7idhuYOt7kFtK3U/btQ5t1u8zP45Xvd" +
            "0D+A1cAa4H7gAeBB4CHgYeARYK3bvB9l/Z6kC6p4BngWeA54HngBeBF4CUW/DHcXhnKd27zPjfSvIPwq8BrwOrAeaXrg9gIbgI3AG8Amt7kaVSyC6HgE7lo3" +
            "KeCo+k3gLcS/B/d94ANgC8JbgQ/d5vtI+wGl/Qj0j4FPgE+Bz4DPUdd2t/kRxe9AeCfC39LQEbfC/x2w223uofi98M/DFPYh3VwPVEtgnsfci/L7gA+x2cjz" +
            "QTsXWOAxihd6DOMjlPMZrX+POd9DGxTKWOyJSlKZJJ3QozLphF6VyVVVG/CtrNxIX+kNFXGb4D3hiM2U4k3ufYu8X7jx+RKf81zneSS5cszZ+J5wxFduSvEN" +
            "RW6jz9sqqJXvUI53VYmd0GC8R5TF7H0qajH7QIS2IK6qh1VuJWrVh5T8I5WpJ6xWNM38WJWUE3ahUZ+qklq1TO6orPwM2aqqPqdGVn2BvGMaOr6k4quqvlKZ" +
            "Aqdym8pYR1XVdhRVuYOn2wlvx9cgn1DV8Q2v51v+3cW7/R3KRr6qjt1Ub1VHh7GHlzTa+J67Y4wfeOofqcFVP3H/z/y7l1N+oTbvg7eyqg/f0R1zNUQuk8/S" +
            "MITz4O/oOFtDwoZzND4M83ngXESg3wsoUHUe/y7Et3KXfD4co2oREhtVxgWUp8pYrFHjjQuRaZdcdZEgXqzxETzfw51LROhSctYol2l8kK8QzhLhXCmSXIWG" +
            "GVcTqeoaKhcDfK3GB1qrvA5Fo4Zd8vW8xl3yDbxpN/LU53jou4jqq1rK6cso1TJZ+tyUpGXyFyY6O+ZLE6PWYCyTvzIluaFhG4iVDdvxPaFhh8mrK9pp0khU" +
            "fm1i5B7lfPOYm3jocTeG7G3yLpOfcDOlsqFhl/xkyvMUpaz8hko6okx8JOlN1EyMDFO4h5mmFL5YPkaSqvLyjuPfX0tSpdv9rIweH6lsZDy0lkIVyjrGiW/A" +
            "8UibGHVA2swDb/LvW/hWSW+LiHfgdJTJ73Laezz+fRHzAQ9sEYGtPPCJwQOfCuczg1e3DU5DXt52OJUez16DN2WfwYvtoyQnKX065Z5r0Pcs/n2Yfx8RBa0V" +
            "zqMi8WOivK2ivA9FeR8yWZI/wodVy5LyB1lSP0ZAO1yW9ApZMv4kS65PQDB3GLLk3omPZ75LlvLm4pP/NYIFu/Ep/AYf76dIV/QZPsWf41PyBT6lX+Iz7Ct8" +
            "yrbhc9B2fA7egc8hO/EZ/jU+h36Dz6++xeewXfgc/h0+v96NT/kefH7zPT5H/IDPb3/Ep+InfI78GZ/KvfiM+AWfo/bhc3QfPlVzFVk65ix8qufhc+zZ+Bx3" +
            "Dj4j5+Mz6lx8Ri/AZ8x5+By/EJ/fnY/P7xfh84cL8PnjYnz+dCE+f74In79cjM8Jl+Bz4qX4/PUyfE66HJ+xV+Bz8hJ8aq7EZ9xV+NRejc/4a/Cpuxaf+nMx" +
            "Qg3Xwdd4PT4TbsDnbzfic8pSfCYuw6dpOT6TbsKneQU+k2/G59Rb8JlyKz4tt+Ez9XZ8pp2Fok5bgM/0lQievgqfM+ZhxP9+Nj7/cQ4+/zkfnxnn4nPmAnxa" +
            "z8OnbSE+1vn4tD+Oj+8JfPxP4mN/hE/gKXw6nsan8xl8govw+UfEvEPRZeME5U4F28KJyl2KruzTpbsVXe3YZMr3KLrWsdmU71V0HWx1n6Ibr8nSBYbuapQW" +
            "G7rZcY9blmldqbIUlZgsm8euH2VLbVWj2nrZqLYxo9o2wGkY1bZLHtXWwwinS4eJv871rAFrUlE83sT6UTvllRA506veGGXLbQ8o1bdo9Q8q8twHlLBsyyG5" +
            "fNWSqmKPJB1NgcBDCg/nIVx9m+aQ1hQPk6QzN7IZlQ4h8LBSXylbG5nXK0nrR/WM+rtUtalq1DFh+TAXa5DzzmyXRsr3K5L8gCIxakb7/59mUK1OqG0jsx5W" +
            "KNC8VpH2U2vTqZlaFUX1FN8iU7V3oFqqHFNetQmV98ytcqoshbwob6z+KwXWFP9W1Fb918BjSnmpJxWaJlmPKemIRlF3L9W92albqW7gJVQV5zvtr26gMtAD" +
            "t1NKQ05WOZOVYhtZxZTTpKMCi+VLsPjkR9GDKklVVY93K6MO3Nm/A91hue0Y3voRjbY8o7rtmPpqGb1iKI2l6SEZIwpF4ui2X8NTIJrGqu/VRNv6k9ajub+n" +
            "5s4wOPEeItYbciJMjVQqpLuriguRY8ax9cdSp5RlRz5bcmcxr+zM4yiLdVzbcShrPcYLnvu0SuG5R+NZEKherbUdh2EqomIMRK126kDhxceDxdbKOWRrrUxc" +
            "9zEDbQ2nQZ6C62Z8xJo/YpL3EEniMeCOYkjg6sdkrwLnCVlUfL/Wto7Be+avK61fVw46cyMa5T+vY68zaaTyOIa9UnoCDFslPQkGMiSNKW7P32kGHuAz8KAm" +
            "3yX3tFWupspmVPZgCTT2tGmrq4oQfXRPm7GaGHiG1lOvoUerljTO6Oip75Drn1Gk+Zt6qx+VV3VXFSHr0b1o6aruRknSaW1skvstjlGB4+eOCsveGyTJ5Nxz" +
            "ev3v5OJzaG6c4O/lttEL5o52JpzmMj81l//hcN40J7mgtI1ZMHdMWDnzmDTFOmbGH0bU/0FeUoz9mPhX8IRblKMEyqkQL2dfBNY3/1Ge8afmP1FKviT/TC0U" +
            "i+iMvr79LMin5OewXyjPYmRHSc9hZEdLz2Nkx0gGVqf3/6jbp/Zfm0eE5Rknth0R+G1bRfOJDGy+qqpYJyYu5+0zuTfwMvEjSakzj2krr5DqX1Jk65jBJpjz" +
            "vov4Lau3oifybydPlY6SX0DrjpBcOmbi9pyZmLFOQTteUerXKcgHnp3xGx5u+4SNqJBGNP9Gc9pExbc9ZrTRiPnBko8Z5SWHcRfpa9ueMJqh7onQHqNtNw8O" +
            "NmJnUhkWfZx8IyquG9H8nKFxAs+aojTI44Nh6R1FMhXN431T3t9QnvksZE3gWflJn7qhXbWelV0qxgSyA/wy4/DmwyXy05C0HVdeEkabn5UrCldUSKUWX1pC" +
            "MJRAMs5YqDQvVKQZO43mnYY043Gj+XE4J6YGBFPVkLPU0wJgxqes+VMmDTo3A4cPQ88nZ8YOo3mHgTmauky+Gfqf4kyTm6bp1pxpSvUAC+eYwBZFCHdnRyER" +
            "x9l1q9LWsMCLZOVzG8Sqadtm8GxOj/hCKvkjGGobF3+WcNC/9Ubb14Yz4Q7p2yzSmduNSmu7MfgKKL1UXoIVwF7nIn09VkCD5KE1PymnB9vAMH/GgG8zUvVx" +
            "juHBb1PBQTkGOdFSVDTmD9JIKY/Jbs/v14/CwJZAELaVN9K4nudaTWMsvAsa245pGyME1RjsG2PkwItKYzlkUT7T3J55fGi/NYmVHtLlFWynfA9jN8NZ4VJu" +
            "YT1zx2yqkBKbvWit2Rv4UJ7vU9tVPouQxUe3q9UX6KuqivKF/xd3/T0qSULaJCobewMnIfvTyoYK151VNNNH9/KcXCKis6uWFN3e1zcCTSkg8bCe7Y+pHRH0" +
            "KBNSjfHQL2LsVgkRwSdql7y6+MaUGERowdxdstjMAnUV2qosYTexoj47eEpF5api28mpVG9x1T+uy6hJRVD0ttBJWr2Vx2Vvp0r1PregFR/BuU8dYR1KDhS2" +
            "1ZRxxgZqsVq/gckjrIv1tr1GVXcR36e3GylhzNJa2Iy5LgrXw0jgkQ6/YZue76qf75LmnucKE19q5SUuXp3WvNg16HJrkK9ja9kTTPrJ0MRq6jVgwUsLXZKy" +
            "S5bOd0nqGGmRS9LOc0mFECslz+9XrHCxLNq8V7SZ2k489Y3R/I0heReC37awwHsQ0wX/g0W1F43ei0ZXSGHmPRTMM2OlggTUM0iYZqjiYpaedBYnzztsM3aW" +
            "/ExHRinoRUWf97CMGjUKlHk+tULyovPm0Wa76lIV1DYCtR1K/9e6XX19Dax5nnwuGtl8hXw1HCY6/xZWI1oKVhv2rdFPoPTrnNN8RyhB0GwzIEayxIyj5gXq" +
            "vOB06iN1Aowv2Bxj4+ysbZvEmDjMlhqiVcXDMUafGRWS9ZnR9j5yWkT21ivUJ5Js2w2oDp4UY3+GteKEUwJ7VXc3tvft6DjxRkgpvlKmErkoQ5mfGLzMtk8d" +
            "16lDNPNuIYNTnfkNpvELvqgqpOYv2KCCB00SXZGXJcKqdx7XVEAixsaEQghrfHS0wIeO7qEjpNPAOstTJw2jqogWElpHBCEs7iyuRv3nKZyTzyO+QLYSdLXt" +
            "DSpd/8djytFORRVy88cK4/WoT4nFWSEdnOzrQ1O2pFtnpFrH2c0QrXPxXK7AJ07rSM8ys1pnZrXuU2qdmd26VdQ6V/Mq3jpTtO4DKt3krRMVZbXOeCpscBJv" +
            "XYoJCi5Dto2sqru4wpEc6Slt6zOWVRTeU1XEuWSf4XBJGbhknzHjZ1b/M5OsfcaZfQYSW30o3FGBkZZYsLpsftjNV5vH+2tabXuZGDNPgNsy7ua9TDTN82TY" +
            "Q45o1LANNHjIlpe7SPOyF2nek+E8cjKLFOzEWwhGKk13xe1wp5u4s3gChm2x0rxYkdredrr/B1o0qCvfezjVdRFxJbLmk7rasKD5Iqe6/CfD+eSISoZtTMmE" +
            "HhIAm0gmMMiEQx0SAwmUeZsrZK/BRcIGl5KWCBhe+f69fd9BKCgXsevYUia9rxx5p3Evkh75pPEsnHzs0nKD9LlB0uELQ1IqpR5FUg2pV5G0KmmDIuljpI2K" +
            "ZBjSG4rkqpI2YZGOkTYrkrtDelORPAZJljxDeluR8g2pSIEN8V8kXl7XpNXKTnm9BvMU2hZXPoRBVHw6Bifb7km80cMH0+BmxVpZWGawjnpgEfUzh7o39WLu" +
            "S4SB3psxjmZ8zpo/Z1KDJBWTingJl+XrB7MkN/K1zttzpvBnSjlzHYP+uI45+uM6xvVH6Ip/+vdMr8H2oVTL5FO75sBg/4LbXSUaxmk+b+STGkZ8p/yUJvcq" +
            "YHeqgXYWwfWCu7N5H/rIG96TMNVg4R6+ujfN+Ib1Br5UaMtvo1OL3sBXdF7R/A1TepF5m9Jbbm1XsCh6sV5oKTwNs04sgAfBGpJUqppuzx6ugLzLh+w9DNlO" +
            "+X2NvatQA5X34Hygqe/D2aJpW3hz9Y/hPKsZO5Qekh1cwanQ7uY7SE+gLrEZLfWp3jJZMnva1fp6aBQ+rV0rL8VW492HHu5Q2rX6HQqUKr1dr94MDYVbi/Bv" +
            "0lYVj8eIf2K0a807FRmysJ2b8aVVyLcdgbYetkAkrN/O2Nwqn8HTtBs0H5tYu0HZvFdJEhK9qZWij5BrTmHvM8fzQapUCKQZlyqi1PpLFRnluXhsu4vK28La" +
            "Xby8Rl7eW1ktfTvL/w5ajaWaLp/sdZTZsJrsSmwx5F/QWyEvpV3maSiSG4Z9tI+Gfxjpf3dwZtg64PBmMUtrgI+ltTohzJij8rdtTmkWQuWvElpfyk4Iyc3f" +
            "KmT5pA3KYwK7uNEMhYv7qz/Rmr9Dgwfj3s8YeGpJ82dMnrGDqlGadzC5QT7zLHk+GSrK1+DnxUz6RqGjfJIaSpVUpqrOSYLoT48mX6gSz7CL1J5MNzaRQkzM" +
            "jg70Zlq/eYNo+YZK6yuFeBsNqCRmRgM28Nol6SCq4YycGq4UNVz1/6WGEZkaRvAadrLmnVyKHFyje4bdqVMNr/IaPuVLYqXGMDOb+cz08Jnp7abZqH6VHx5W" +
            "f8ptpuoerbx6O9Crjaj+HO4O4EtgJ/A18A3wLbAL+E6rLqverVVI1RvIt4c+31PwB2T+EfgJ+BnYSzG/wLMP2IicfZTqQ728eq6OmLPgmUdqB5dQR85lJKGO" +
            "vI5Vn50hfsnF1pEvytMcLuGNnq/THrQII7ZIdpT+knxxFMIVnElWn+ItIt7YQLzhUx3mQNIZu+S/YdqJJ7lWXn2ubn3INaFK61fkjLAOE6FFTAQPxXiTLzXk" +
            "gnkpsyIOHrW2xSwwV237kmWsUE47S237qj9tntq2LYvG81tfio6xtJ56klcVPqixQjErKeMEnatdf5SdrLp1dm6fuBpTfb7TJ2yqvxLOYcI5NCcxGS4ukcTl" +
            "JOF6ExU/Y6v8t61ItlXmuhdXsUS9lMu0tqSaYFjnqI7XZc1PeU3rXNWZrAv09PmWm1SbtOVEgcBJlGZV8VGpwzMi1p/P5ARXe2Snag8Joe9k5nXOCxz9jSi/" +
            "c6ZZTk1zKh6t9ZaKyHaVFA+f5rCBxjkhpDQq78sLGWTBPmWR9rX2nSYtUOfpi/VLdOk81bMbcqKHSXsgJyodMfE9FI1FMokODUP4A1SNBulHqBoI/ARdA87P" +
            "UDYwbHuhbYyRfuHaxiEkLM/iwvKpwU66c+Xclsz5Pg8FzieDtvgY6ndqL79I53v5xfr8MEslqr6ML5ppcvMidVC52CAfEopJI1kvP+pYqEqsQxpORx3T+ttW" +
            "B2yMkMI82HyBur/T/pPHSyOlQw3D7eE1XKFT31fLJJSW6AzfK3UF36t09Qptp3y1ri3RejdUsOXLumjXHfnn5V0+Hftw82JV7tmwAVub1o5tt/lCVe9pvkgl" +
            "kfcrenn/uEKl9/CRvVGn0ns1Kv0KXblBozNh9UY4S3XtNjjLdP12OMt14z6tR4jUnsAeee5qxae23aFQzWrzxao042vWrrZDWsHC+pqpThCt+svyY4/OpVQt" +
            "P7Yql3LC8mOPIUovnblsoMPRY6tJLTr22KRPH3lil8/wDktFeHjEcRTxV0Qgt4x+u1CS0a6P/FNl9TV622Vq4FK17XL6Nl+iGohzjTxp2cixzVeoLBU4GY6+" +
            "dOTJzUtUldMOW8ppNUtHjkvTKpaOrIUzPk2oa77SKaIuXVj90pENafIRS0c2wpmwdOTf0plOWTpyIpwmOGla0zIEUplOWcYTTFiWlemIZbyg+mUoPKd2TONh" +
            "zO32bOcL5BbOJLfyabyNM8ntnElW6upLGil22stwVun6Ojh36MZrcO7UXa9rXKPjB1WBoHOgVd6ILcOnkVKne8+SSKnTufqJYTYoOdnU7UbgKvA0XcN4/wNK" +
            "Twcn1HfIvaUTSelH8GqVLkDkVd2YFpdzjMQjrklHmO2uDc4xeLvZrq4qxvJsNxpJd9TJR+14GszbEwgO6+7ra9eglx2uq56yHe79igVHhYJ5Dh2Ptu7M5VE5" +
            "vzwKPKEW2yo/GA0cuqS4xLnJKrNWqfykwLpDpYQ8/qSMiuXkJwtU5Vs/30zLSw7iV0sdGVLgLhoHpBpMmgijvvoxvf5uVZ67TE4fJwTp3L+YRpKCFRJZQR1y" +
            "yuble1n1485RQuGRjtTnpExBuXl5LqdsObtsObds7BPVq6kCZU2xx7kXuVdNKZjYtarX9Iu9Lx3rHC9kbjhNzhYIF9NsdzgU1EatXUWnRkSieXBlZ3MNyOYa" +
            "mM1F2XQaqdRkjOimrRFf7Hn8DpdVP0lTUNWduQPkhMAaFXYSUg9+Venkfbp/3qez83rSeVm/+dSrz2ZLaetc6njcuaZjiuzpR54vzhs4U65SV2VdE9/B9wuX" +
            "o9XcoaKvNNz51c+KqUgrAkrgIbVtmbyajlrQj29ZhrbAUXtIefDUf8tUKoAOHMqds+Tq5wYU9vAghT18wML4NVbOBviImr0BPqIG1vIOPcF3Y4eAEgpQQkHg" +
            "0QGVOrQhK3XaXBB4bJDsj/372R8fJPvj+82e5gEl96qb5tERIFQDZAg5GTEyJlzIz4S8ZKqaYr0VrhHHctUviVBxp7OsC1FTkZjxYhFZtCbNHEWBJ/lY5juJ" +
            "KcwTrh6Q8N5+Ce/lCeEtFg0rTDUMfu+TYS+R0jdXRKvQ7yya3NdX3qj+z03yrbJ0p3qR+qC6VpVWq+vUXer3qnS/ukf73vWzS3pALRYaEtQ/BvXvWpUUv+tU" +
            "Se2QrlclbZks3aBKeod0oyoZHdJSlY6YlqmSWSUtVyV3pXSTKnkqpRWqlNch3axK+VXSLapUUCXdqkqFY6TboC4Z0u2qVFQlrVSl4irp13St8wI/yljLd7+X" +
            "dfk+faf8us4e0HucxwLVL+s9a0R/egJP8eGg+84OCjg32I4Y3NRbvY6ueHR+jf1Kxvtqxvuavko8C6h+PavYp1OjTMU+rWYk62YvZsKsbDRHNJrea6C5+NTq" +
            "TXq7Olyns3RvAIneSAVl73QEN6aCjE4gqjekggrdS1X3poKqtwrBnlRQo0PC6vWpoO4Fb3vJx49MKwyXeuhZfX2u/+rrG/jvf/v6EPcb1FbOdLcnnjkZ2qw7" +
            "J0Mv6Pxk6EU4b0KdcMa2vDHr6GeU1O/oJy3KU0c/vWLnuofv8FqjOBR5iVhLkn6jah7vO0ZmR1+r97fA+b7eK16CcJEoDsGce69+Gz63UVJ6jc1vtlLXT3zz" +
            "D8liQahg/wbnjinrqYHCbSsNcypMR25uChOOb6fcdOTZD+3OXMqhhO5uvk8L+5JuxvTUGwRe8zkuYcxxU7PcuU0kf7q+X3MZtJubydUf6fW7GXPSc8PMOsfF" +
            "s5ZUiX24Tee5T6n3y9YpWYSJbXcqy4g40Ts+K6UaOIW34zV1KVT2ZRX6styMamAij389HZ8uJz1EB4km8yEha5OrF3UV8rI7nTdNaducU5svZwzdr/6Yl7+G" +
            "1h55EBamrVAjxji3FnwM08JHDK9z7O7Kmk4XIrq55iEMZhppMzXSaHIX6QS8mk8zFrTHIX2WIdG+68kWd3m0jkc70tLDRyMvMHGZ2DMqyu5JJ8yvOOIusTlT" +
            "AErF4EcmObPOt7qsWS/gs67mzrqamfUCZ9YLxKwXpG+Ued5DhWHrzFxBfx4o4I13O0xwktCeskvAGBaPyCrB1b8EV3YJ6UVBOorDAmoWC6g5LJA6ylAzLCCv" +
            "Ux/RHtekHrVAbBIr6Xk2nQfQBS12DBU7xjPYJRqkZ7FJVErPYZMYIz2PTWKM9AI2iUrpRWwSmvQSNokx0svYJMZI67BJaNIr2CTGSEfouqf4Yld/EfI5N4VW" +
            "agoEiU8dIEk2dO9Heqg0UXTPA42ec27WQlZzT9GE+EgdwCpLiv8oC6XtfbX4GOEdYb3vWBbbFTt1BZ7WmYo1mStFFFO/RRVqO19HurVVTcmsWmwv54p3gufy" +
            "2zleb+BDtUJdak0i/wyjTa/QnRVc4VrmxC+rdzN6cTbRu8DRJvuUitKC/PRqJQKV0H/FCDFVcmo6IZU2ctI9xeVk3wlBw7+TlvLIScsq3EtRE91iDxaPplRA" +
            "nPCmFNN6ocMlKetwyXkeIC4YaGiyhef7Kl0MF6b0YzGQXOTyw7glxZdTO6t/5oc5GR2IBT5RnfdewkRDOMv04eYLDIq8wlHOajYrpIq8+o9Vxu8Z0ey5tC6d" +
            "9x6FOqWqRJ3eI8WwIBrZ/353+o2FKQy5dEJqXPFZUr8ZFtLI03a3QgUnhBlQIeV5U8Kn7Z5MjIi729mNPBX05U2s/klf6px3euZzKUXTlO9wTaXDdVQrXQrl" +
            "cA/nqeLU2SExjLosXOBtdig5jCD0w8LsV3SFgYkV/rtJOIsA/05aWsGWelMnsSiSLSMpxsUJ51R9af2nqtwV9jokYlvvsvqXmVwhF7jTfOYlbuQcVJBmHLaM" +
            "P9gs4gSqrqgkk6Eom6PkbI5iD8m3KqsU6QN1g/Kj8YshfaQWZQugXpWuQR35870iaYtkaQPXUl/iAmgzBFCl9CYEUIf0lkoXoRshgDroZyx5hrQJAqhDehsC" +
            "SJPe4Vrqu9BSNek9aKmG9Fu6nbycZUTSgwfSali2RcwCX+a8yKFw4Cu1eq6xiluRcw1uRZ5lzOcHFDShS9KPgvrJs/47n+aQzjbSJD4j2TuEFji0qsjZffXs" +
            "CB1bh3j/0z89b9dZol1zjcb97IohpVGO/STvk6WRupiLW/hcfIa56EjNxefYC8ZIX6h0J11Bh62L+r8lPSawXU2/d855Yr2Dr3gSmJVOOPA1WfDFoxzWBGGn" +
            "GNsyUlErM8TqBTQilJY/7BrRONgRbWWjnMcveLfRb4akI+lB9me8eQ/qBzymdgxjvrcsNDhhDR1BzajkfmpK/TeqTC9wBz8+SnWcDWSYHaJsb6pTRAl8m9V1" +
            "NljXHWL1+YN2PfekpLKRHTLlNGlkoEd+Q5aOZrfwEdjG56+yENO0Rh0wTSlb35kpsa/yIScGJ3uguqwxpdWrWSr+j2r65ooFfqKAmjpow0KAFHf8P2f592b5" +
            "f8ny78vy92X552oZ/1lZ/nmaOHtSsvVDJXC2xnn8asHj1xgDU5wjUlwnUlxvzPiR1f/IJE68URCXGjN+4q8R6n9iMo9YJiKWG6flOyd5sBNh/cHig4UIqxC2" +
            "Huy70wyK1fk5guG9kj/+scUZBc3dfEeN5uxfmFbFXFm3xeK4rqQ2LTpd1TcZS51juvnU56VZhHP7E7jNvJTfeHuzirjF4DTxIuhJoThwQREc9h/07AbGzNms" +
            "foEmD7qcMPty3vXqMlUaaQp+2sX56Tt+gLCbfqEn7REHCN9DHsDp4Y9U3lIkV4f0Az9BGKFpntKVekbWPj/gDlfI2vlp7soIyJwr9Bm7xNTsYvS7A3XGHubs" +
            "oWrzHnpZVJ4Wn0r2BZ22H2HXtpF1Z3FHlsGoCmOHrIEZ34l3k98xmUzIGd+n66RRbP6ecYtySfGOtHQ/R80VeeeogTUq9KO8FOFCjRefIVykCQPVyESn3905" +
            "sfwxyj5ed/M+Jio6Vy0vKXbE5rlq21Z5QWCPTBc9+2+Gc0pMoRHWGjW9T7jS+8QSYnqb3xWT7SbeV/4iKv5FVMwfszTwvCWjRWLx2JRXcolQRycE/mZdmhl5" +
            "OXeboZSVvAHOMXaWLHKlM7HcTK4sAeUSAsrhix9Sk+Kq/4ExrjryVaEGrqBlQie8TpgfAS3NIjgLK0M4tz9BLKz5juHqrr7bIJ3ZXOp42NL54jEb79Y2paQy" +
            "fZvrwTjNmJs6gnQ5TGM2z1VU70HORGC26SXfjHOEBniOIjconf/1f9I7yhZlt/KjIl2sXaeuVO9Spcs0j9iSNyt0zYnNWMFmvJKvwb0KbcnnaWSeLdQko5L2" +
            "bVeVdL5G2tEijbSjCzTSjo6iX/i8yoa4oRH6Z5Z6P+C2hj8iu5c/81yzxLHFLhDKfZYtxpw12LBgboOzjjPzR4+hpdT8QWSq3itSIpObp/X1cqpSx4ijy6xO" +
            "R7H/UK5ebZSOh1i+j1qhrUlrYhooVGkPW022EDWjajPaCtqGnOgFNfLRLsVbNkgaHiOk9ZPC4hQNHjYj9ZuT/pfQNQ+xR5k0Uss5ZMWcKA3OM74lmqSBdDTU" +
            "zoNXqEMOftXmwJVa1yXi6duVGj19S4mBkg0O01wL/3DHf5EWuEprOyJwjeZE0bN97r0Bqf6Qk+p6LXCd5sSlk4mopVrgxuyowRUcnjxzPT7wV2WIrmxepsmD" +
            "X8eQmX2RJtxrHfcGUetyNHYSprjA+fkRCBVS802a7AT4j28O+pBvWTy8AhlSP9XjQcfXfLPIU24t19IrLEJXOynxuiYtBS/Umm/VpP1dGyA6p5YL07VcyGtJ" +
            "51P79/FCkWw+BPQR2X2ar2b1ab6a06cKybpdc8TrSq1BO3GFfBs97XpIfkZ+QZaO2ix/JH8GvW43u0i5TJFu0W5SXlDWKdJt9GKR2K6KfjjGf3n5pEG89ZQh" +
            "32WmzoOnSXOrNlWvMHrWkKzv7YHcs+Zr1TdnCOdq1rkaP5J3CE+p1lNq9V2ZFFdo1hVa9RMZwirNWqX1NkrSMS7Dc8RDZf3NqbXistvgl92aSuc82sBzHqFI" +
            "tqvzsaNn73B8kK7UEiQA+PaAhLpzpbfBqH9Oc36OZji0jVk0cRabdSyZfWABzX6cnFK4Kq3nadTNEdYL3CVpEHhRs17kIXEugL2m/iVNtr6EIKCB5KcP3Ob7" +
            "CTO8kB9u7F8n9Dhvm1tSAo52ijyuE+ZnyrHFG+TyEvGDUKohf0YfG5Cgvo/J/IWWnXkTTWVCn7uRGIln+JGrmSWOlUVhaMcwH0jVrOwmw39/yc7JSlaIXVRo" +
            "yN10/SQUY0aKcTcZ+3x7VMSOOp9urkRzeQsxRiW8koLucKk4ougODxN3Wd1pYe3GGIkfDkL5KRP3YNmxPZnYg+iOxuTUjbTTlIhXam4MN71+5+9beXhTKtar" +
            "pEgbMhnQq1Lvl6mSenMihnl7UhHrcyLKvA+lInpyIg7ywqbnt0egFvto7tv1rAukjamguEDalAqmL5D03AskPesCaX0qKC6QelLBgRdI+qH/29dnfLGvD/+M" +
            "vr7hfX3H9/VNBC/wCyTi4gAxbshtcSZyQqr1VSoEw6y85OL0SwmHxGf1YEpJxxrpWTm4+k0jdV0kNlinQB5xtypXv2WQOWHtVb0nOjcKZ+Xkfyud/1e5+d8S" +
            "+d9M5ae4aZL1o2gnd0qts7VMaJh1jlD3XSPGpdWFQxA+pPptQzwWPES8BDxEvASkON3iljx5TevV1Jo/xHpNc6jOyBzSvB5bgzi60rjpoDtCnnjgkECPRhp0" +
            "JoHcP0FvvwSsf4IN/RIo/RNs7JdA7Z9gU78EWv8Eb/ZLoOck4Ene1rBYh8M7vLzkEy7KPjGqPzWqPzOqPzdOU0mCHcol2K/oBJLGilT9X4mfdAxfIw4ryJsV" +
            "4/waWChX/SKE3UHhJ8M0NYRDIb1u4rxKC5g/BocuUP2F4VThGDHDA++kbCEnRIVVfzkg2bs5yd7VHFtneNtdymmy9Z6WGRAjZ0CynpESuxwmmOcwwTy0Y1Oo" +
            "+X0tdd14WErHmC84JhNziKMDcJ79IOUdZm1JecusrSnvQdaHKW+x9VHaizW/yvpYc2Re6ufzRSnhyEnYxjn14NTLnAyd7J7tBoZBHC8dMjA6h8LNnuZPoPjF" +
            "xAYEYTagzjf2U+cb/euszqnzjQF1vpFV56dcDy1dkr59I4nNq64q8uZQeM1VRQdlKt6QW3Hx4aLe5s+zl64rd1WUpn80ma4ou48b9tPHDUP3ccOAPm7I6uMX" +
            "vI/DsmruHVhz735q7h265t4BNfdm1fwlrzm1rHLq27Sf+jYNXd+mAfVtyqrvK15fWVZP1w+sef1+al4/dM3rB9S8Pqvmbbzmg7Jq7hlYc89+au7pX/Px0IrO" +
            "4ur8wBQ5lHOd00it+SyFH21UHAtFfsZ8Yc/PV+QZC4R3gSJneNLM4skG98tmr7nJlF7XPjd3md+b0lEL3Ze7r3JLR6903+9+2A1lf517k/ttN5T9be7v3T+7" +
            "pTe0xZ6rPNd5pM3aXZ7b8+/Ml97S5hctLrqkSPpMO31Z2c1l0l8Oyz7BX8lP7M7X6MnPHbBGDelOTdKrpLs0yRgt3a1JrtHSPRqd192rSe4q6T5N8iyTpdUa" +
            "Xaas0egy5X5NKqiUHtCkwkrpQSywSukhTSqqlB7WpOIO6RFNKqmS1mpSaaX0qCYNq5Qe06SySulx7f/V9iXQcRRnwn1WdfeMpBmNZIwhWbG0pV0y3gGHBHKT" +
            "ZJEcHwwhwSQkI0YtNOAEkrwQ++Xt283vA9kJxsZgMJhTvgBjfIG5MciyAUPAeGZsixvbQIAswWDCGbD+7/uq+pjRyMnue2s/TXVVV9ddX313KUe0Kg+byujz" +
            "lH5TORLIYKARxhynDJjKUVDDVlM5mivbTOVzAHl/bhjx5A5tmAWOIgyA3zELQ4LWzb9noqMGkUBkbf79SApRsyIFqa8qDwAlHeiK/O0mstmI9Q8JQH9KEkFp" +
            "QR8XoqBA9UREC7NYwMUPUvJvm+gpAxZTj1KRGPjLkE2IksoK8lHa6BMkbTB7QLz4+bWq/EiI5mZj8zEK7c/O1nU0Y8Ra57CWFGLyc/C9SMAcc3S9Qz9i8unK" +
            "y8Yc9Wm1DIcb+7M6pM7RlNlMe4dskg+Z6CPjAt2IN5zzfzvyHSo25WKmiorTjMeadukh2biSI9m4iiPZODAS2Uhs4nKvIBqFum+EsaSRqnRA+FXynKaFPCc6" +
            "Y/Wuj3ziEmPhFEjb9iYacJkZ0wwc8o6RsMLcu+bEd01l5rsmieyILCV+R/4L7X8zidHU13shT8+y8l/YJKQARGDy9s9MQLb5SMjkKT+f+VcTadpTLsAHW5Zt" +
            "SR4KorCCjcL8ScK3oT0OC6YKs1al+4yfMD33odmWOx4dwkw8Xp34oanN/NAkkpfl5pI8Y+JcRqzQbC/TauO3HfrvNqp3qcrH5jvCGOVT8zF1s75FVz4xHQGW" +
            "/mIiF/NtEwWLAJAMrhwAsHSC8g6AJRjEgyZqIr4HcOmvpvI+ACYIPgDI9KGpjDNYLHFVxPZktqXSghlJn4Rc1pSlKPZq0oJasyQi6wr3PtHF31GE3EDaYIld" +
            "1RNy/XXcVSOoSag/+N1sVckYoo9iZ0HvdK7MY+jp4N+w7b2RJT//77R9/D/a9n+Ic6YJDPhs+QpTBNKKTzKx/afqzOSFvorUqybqS7jfJGLzuOm4MzInXyhU" +
            "0k5z1fqMlHuYImWF0IbPZOtJyyKTlfFj4yJ+LMXJpr4rGzydXqMBXKZopBnHC+9WtGc0tefovmWkFiXyCY2Wg6qrQfLk4cfu8Ll6WzuoKRkuJuv3DP1SiMl6" +
            "Q1WMpPIHppimcglTmKnMZwpPKhnUaz0nnL0DpvpoDM76Ih70xcJCU1Khe0qBWKVYWG2ihkirohSPG4TI9MWCt7uaeLvidRPkhAYXsbUdinI8WletOhyfuEew" +
            "IWsw5vFJyG40oO1aUp9I6fJzphC40GPhUhZykPeavssa+aotknEBZLxHZnwZMk4MMy5ghYXwNlmVUvl14bJhWS5j2JJEV3VJOGJNPhT3U6XTpROrMrf+/UqC" +
            "dhSFiEU+B8mlSHIpTC5Hksth8q5I8q4weU8keU+Y/AwkZ30vQGbEagHeyB6NlV89E84LUuuLWPB4OUvEgkxEx9cUPnxpkXGlEdjAAYqFwocTmBFrfO9wYp6e" +
            "EUU7PVIE9DPfi42rkPKwL8SJOuya4v52fSR6GkQbxwQCMHjftcMIIqd1PV2zD4nt4oux12oy+9htKuSVYiRfIbXCF07MV0SdNHaTuh7dh+B3eTZ2oeYr1OZv" +
            "1/tcq6/9XLXdEQVTcRHtqVC92PEFoJOxB25Q2kO+ihSp2aIaleEXGOlLBLPr0E4h90tXsYfUl7T9mrKEVYqFrmDoi2wxnQZXMhTbjecxJ3Z9ZLe/aapXxBG4" +
            "aIvjaPisXwnBEsu4BoKrLXMpBNdY7AYI9ul8NQRLLes2CK617DXxYqHX8O2uIxBpsBhOdrdR8p3NlH2dPs8Xp+bmAhiai9BshzG92ywWnjbQZpGkzT8FGBaK" +
            "mtHAkHscJc4ehyMHbRpx3RyN1mGu5mqe6RrLPAY/ruVaaOSItqvw7lP3U3jH+vBdX/ZqZkAplxkKff0TrAOg/JGKkjkdrQbNzPeXT++2IW/TsundTuLLmGGf" +
            "yHCGyHCMzDCGMgCanPlB5YsEvTgrUvQPK4tODCv6TJFhqswwKij6jMoX9fii5FldWfw5vZRnnk3quvjkkIpuOXNyVxZ/Ti+7Stck/JlcJImXixUuN+HVNUw+" +
            "LKUHyHKt/3AdgyPhi4YRa1qkH1Z0KLavVFFoaUPlhOESleot7+s/+RLciIfGSyX97J8OIqF1BEhUS/kfwEXqB1KV2bcnB8rAj5MteSROduRIS5A1uo6cfQIc" +
            "3wws4UnTWc9+Sx1RACn1Huojeg8rzahfT0qQTxVivGGiyj/L8GKpIdwrw7ky3A+01dfmqfNRTHedwHP/5QatrA2ipLdi00tl6hMRfdjo+xsZipO/kZl1B9TH" +
            "TK23Dv146HPrQh9HuxP/WuFhpAST53slwmccn9zv9RJ6LNqqFl1l9E5y9CO8LQXOiAYT47CYvVpZWIoanlF4DQqKkwMhilBJa3TPQPdCW3VYoaOfhKL2iqJg" +
            "+X0JhYud2PA1pEd3k6UurgvsU1F62CLNb9DQhngivgfK66zQA+X1kecbIs83WuSZ8suI99xK49NnVS3y3hpKaqFVLIHrF7RN5IjjBYFJApQ/YR4Z5yE9P1zT" +
            "T/CnQ9W+CAFey2/gC76SiSZkT9oE9YfkfiOjXc8U9TyJ7Z+kcyf2CfVhOfWh31RvrcNx01ZDsMLS19QhyWKsrUP/dub6Ommz7SoX7Uncg8Y6JZqnwbI/vGUy" +
            "wBT9zl2il9svQd+QqBAxV1HKgpslbJzKgkElVahppkNy2DOQtRU8L7OEhfB34MP5MPXt83V15gmhc5jjRIFk6UnOYfLPon4HkEPw4DHAYGGAn4Mn1C8b0Epo" +
            "B/xtcmRzsqHHEtv1am1DbKWtCIaHr/QWgVsSfjxgVOncxn3USZoiNkicSFghioKW+aZGVZ9srvxkc+UnPo2zgoWuw6Lfm5VVmtVVssgnMf+TlSyq045xnBBh" +
            "VNorhdWw+RwJz6YJ523SCNXwXxj+i75q81XmZ2FBll6hyp5/XhP+lJ7HlWp1Pa91PqudqXQ9q8E00UbOXUowOXupropHI3xk+DiC14M79Xt0JWOtNUN+4g2A" +
            "xqDZIOAxENzE0E1VHyMVwGUMSfflDFUAv2LEndi7hIdupN1wh6XugoV/p6XthmCTpQ9CcJdlPFOHTh/NZzHg7DkI7rb4nyG4x7LeqsNdZP8Fgnst5+0o3Akh" +
            "QBFhzTqrfRVTLxoskycr3OxloAZLhWlrG3OKgp4Y+tpfNdCBZOsM34oe1rntGR5rvxm+RITGPX6tMCqEx6+sRyKuDTKj3BXN3XFLNT+J9u6INJZcpUwWCXtK" +
            "uD3ELoSnkjDjngBVX4Qm9q4hHRkDkoCWFtCI9AbYgD+gIvw0rbfbxkY5iQw6JzsPt5cjDca7Y17Mkw7hmuplNV5M1jPgeI7wcdb8iDDc+6quObGxOPDrYHwC" +
            "51BFVPEjNGGRDidGdpGO3gq+ZgDQEg5dq1xPHaKx14fqyMBwZv0B9T3bnF1fUZ7vdkof5nbqP4fZHsqRNekzgkTom0lAs8nCU9O8mR3dLP+i5vns+2S9tFZk" +
            "aK2Yvs8iD0+5yyEhe7lODlGg8jimLYI0cu4E/RJ2jP9FIOnrMUCf+mzs4P3VJ4vwqhiCIahanh8CErWgKZGO4Xuq5DemXJ82KmxivrWRrw59F/MxoBrGjoGU" +
            "S5deYkK5l+GnNO4MlElPRbjkAqhJnOerjxBbURBkpM0L1d8p1lbE5hB9iaZlKbyygfQ94AWoYue3M9Es87J+wbBB0NW8gHhGta010w8izNHTm0mtMf2olR6V" +
            "fgx/tlstZ6JIWZPDGByY1OeZmq8JrRXuZoEbxB7fU0Hct9QRFm3kQoA0J7XCPWzNcYjECch+L0uPkkuwB236pSboQnLZ075QF4Y8FwhIeA/2J9bS9FuhcNCS" +
            "OlFqHgSIpajQjiKWlYpvWkvX3Uxq8hwpOG04u3EYxVZfoh3RxzEKpzY/K1hu6VFd9zIkqmOy4dJBZ6TZ/2iT1FpNgsMbCxfHt7Shb/oaFgGNrY82tj7a2Pp+" +
            "YfZYu7HwaUP00wb4NJDcN/SjbtAFDdFPsVqfcYq26omW1LPUjUT6SUvoYmA5CbLVxQdMEJw+NBxKFqYQyJaoXbJwGvJIhG0Wc48QOVa4KfFuRbulTSdjeSym" +
            "kTiJ4un06sJTMpooTHLxgxSxE1OFKRl1ed+yPmIfiveT3QZ6M5l+T5PvJ8tFlKCxpscYDFHijCqigYasKTpkTdHRbupHPagLmipHu0UWSqOOzAN9vrHCuMVQ" +
            "7mc3mneb95vKA+wW9rj1lKVsZk23MPQReSvD43c1HL9Ad9wGxy/QFYCTmxxVTRlXbmdoHLWWTt91DL1Ermdowv8XUv/dwFCeB5hq3QnKRqbUc5S/NXDlDqYk" +
            "xiPbM5lEhmcjMTxTSeVOpjRx5RutgP0vUP3DBAkVdVFDep1WTD9ltaR3wN/T8LcT/orwV7La0mX42wXPuyHcYwGCM2i1hv+mxtLPYOKzCDGew5/nrVysbWJM" +
            "Tb/gP7xoTVXSLwE0SaFzxcVA5iwGXOVKCK/UVdQ6/Cavd2KCS7qNDq11mnpNA51a1zbQqXVdA51a10PwimXeCMGrFrsJgtcs3gfBnyxrBQQfOvZKCF63nFUQ" +
            "fOTEbobgDSt+S0MRfbUGLF06H0rh6danKnYpcrqh72dxkl2sKhRF6ApnGaANBJUBvaDnyfRsFQsPo3NaYhND6qmuuUFAQI+F7pxXkrfDh1XhDRpZDunNfsSB" +
            "iO8nGvADlt7vR+IQ2edH6jw7MGv1nPAxFj7Gw8c6xF8BKSp6rOthVvRs7AdgF/gbo984/dbh71Szq5+h7naxsIX57kYAb6r3Hy23I9pDdQ1ucSx6C0t04mcD" +
            "9BlhAnzsdnX93/tugCWQlV7YOkJ1567BJ8y5lQkM4Mfk3vFbFnNil+nhatlhqZtpmWgPQ/C2pfdDcMAynoZZ72eI6AOOD7OeOgeRbKCiUf2phDS0P7G+F3Im" +
            "8EwxbPl9QFKn37TSf7bS28xi+i2zfCb61PMMyQG5Xm9zHZS0DehlQA+bVw8N0eClvkgf4zN+/t/yc8sdou8xnXyLilJu8EuhEQy+Haj6VpXfDozwrXRFTLhZ" +
            "6pei9SYWsU7DIs7Eo9vzfQHOtegmgGMgc6ElsC8sFrbBVDSOx0GH9K5tDIP8Jr3wCMvfqLfCpPrfBIltMhHm5RTdcGK/wWl5mxCzdyz1RZiIdy3t5YYIon+q" +
            "RPTbJhSJHS1xmj2l4T6y2iYASu2q7Ws1beYiFcloNOYhHNIuFx5l7bY6Lkb8hm9j3WW1Yk28KtbE21WroEnHVTAhd5VecjW5Btqv0lW0kXO1CcXCdtb4fUBA" +
            "8b1e/V4X3xnV6QZ89xgL+FW5a/Vi+7XIen2MkfGdq06glQfYpg0LjMjyUaKScrQs6HR5glxOu4aGoJ2K8h3k2Bwfdu2gpcKueZwdN0Pi7dBg0SfokOwdQtXv" +
            "mmYs8cfImLw1grlWYK0VDFNo5SHtiYDqXBvYOQmHRdM2hJJWQmLC/SS5+1FmwFNsBjHp4SB9irj6uQWaWIytbRMXaHp2B1NHMmUl2hw+61AXq7ep61QlY+4m" +
            "ntxn5IP9CUHA/lGcoE/CCdqq/Dv2/Y5I39+3Ru47zBbWghMWcjvDxuvCWhEZYQCF/6+7+B+Xq1eFPXyaYQ93MmI6FqM9PBU5kD8LO/iRpS5J0IK/JoFnpb40" +
            "gaA1dNwqzAdoFbYR/AvJhgD+CflB4SjyH2OIhXhqc1HQoe265cRuja4nGtODltYHNX5s6csg+MQylkPwN8tcCcGnFluVyC2BzbBEB2I+d7VeLLdfrWtw5uY3" +
            "IqcKre8RZLlK3CTgjJFSH7wEAlgGK4G2z3HMz6R/625ebOt6nMHPdjjWeNculrtGh4fsNbqWm2cVs/MsFL52aAAUJodObT+z1HUJbLy2IUEwdrMm2bE+QrCb" +
            "+dw6k7h1TzFBYc+zyrLMCTocPsvVikLvFYXeD8EhS98MwZBlPPQ/rIKXCnsYdc7ItZZhT6M3tG6zjB0tY0dR0oyei+AEPQ7nB+ht9BJSzG7TlNxS5PRml1L3" +
            "/aZ+r8prMLT0SdHSHf+ztokqrtPL2MhBbGT2OmI2TEQTtHlabUfLm+TNXIXnmPv9CEVICaeuEbwL/woDn2DfqwXc7oBqJ9jie9qvBkw6sR9sP9IS1f+AaOFG" +
            "TVg0X2AI6poMsucTEdM+X1ULz7P8i6zwApOqFyPYSskB6PFVG7BL6DvRHSLGnRgPgE5PqDtUZQkzUCtqk44e3gHDf4bkhM8yNO+bhHzxA4d1TQ1TQ3XI2amU" +
            "59JY4DTVGAg5W0F7V+jtK3TYU3W+1xQ4M8Sg/+9cV2MRrV3kKE3HBUkN6HqMQqB7XsZNiM+uRvvwNsGhvE1XO9TfyWt4fO/WLxHps5u81k7GIfn5yCPyD/l8" +
            "bQp9vqYXs3SvfThPs2Omnq1kVNmUKarmxBJ+9aHD6tNwo+/QKrZPb5K2zzwItpv6JUkEfsb85P9+oy/RywQZ0bGrq68R+ogIDYOvYMrOQLOecmEvI3QEwMKS" +
            "cFcK8NAKswGDX4aFCCNfhvOsjIcZzA0BBh0BQ1lM0W16maakHCIQCGwaPQT4RLgLxwZYn2f49TEJZ6KVEkzC+aeaFawZS0AXI1irZ9SoVVGy6GZi5XA3E2Qz" +
            "LNnyiIBIPp7AZsTFL/Sroy2Krzen+1rBjRK0yLTCFiP9wzW4ZMSO6ZdgRO8X24b217TmuwXtXtNeHmpV43SjXkbfB+Q6IBj76Swu0t1up6M7ihU8PAtra2Xs" +
            "DRAqeaVLKzHQXEAyEP2zfWSqLeCryRa6sea9dBFJaE1djXBER0tqOX6qKcRFSl9iSyaS78ZglyZ5jpgzvMTkAktIiG7HDy+wCq8zPF2SgbvQN5ik16j1qmi9" +
            "dBy6RRgW2UGCtB8jL9rpPSxyG0r6ejsau6EidmNF7KaKWF9FbFlFbHlFbEVFbGVFbFVF7OaK2C0VsVvtNb6I3NWwtwmXnEvZ6evsJv+FTi9i8sW14QuDXhwU" +
            "PL/00vCFSS+elS+uCV8wetEvX1xR0ZbFFbErK2JXVcSWVMSujvSBU/l5Wf6CinwLK2KXVcQWYewoP3Y5xIQLhUsEU5aklv6qsOiatvBN8MJuleJVFyUfoW8C" +
            "Eqt9VUi+jhtMr7alubZVuMr8tmrpQQFO6whXgFT7wDBhM3/+s6HaWjyb2SvsdQan8jkL+RVcyTgCs34FdjNs6lcZbuebyfYe9jn6v3iNKewE6f7iIzK+L+lo" +
            "fP8nhsb332dxJ/aIEZK5a2yViF3tRTgPbrf1lyFYaxt7k+jk29wHwULG3odgnc0/gGC9bX0IwQbb/giCjbbzcbKaOibwHiWO/QsW8qxceJOhVCDRN73bcEeT" +
            "Xo9Q4EHv44sMJX+Hjo6+86ywW3W1FeQj/L+Z6bH8oFp4Ri3h6I7LjDt+qoa2h+NOGDd+KuxsV4VfZewQBFBA9i38wFU8k/xuw5Nrkv9sfIJnKBK9ZCMyai6D" +
            "CL1C4I8J/isv+MR/Qs0giEMbsOYvkm/xEwGqZC/HLzKqX11G9avLqPicUSPVQURWl1EhQkFYKUREbWUUUKAMMP2GJqgMqxzhJXTbuUWqZxeuxJ8lskXC2/mX" +
            "ShMXqQbmcWrk+XJVnphnwZl3NJDtnoPiv+z1Kpx9kOrxwjSMoH8IfIZcdX4u+QqOwzM4UHGPqKGPeOGBfo0tfcTPaQwcwAvX72W8ysczxp2ESlpIDIz7oj+C" +
            "Bo5WCTBn/HMd10E9LfgKRh1BAMxrqTRsWRhiWYw7edxXRlgHWMdX/4E6oDc/YEB1L4jwcT8YgeoO71xRC2+zKuZBqJwYOExG+YnmO6jWJ1TY91H29J22EE3o" +
            "8mYMnUz98Czc5J+FUgv8fd/7mi/kkIenUF0UF4dJ0YZwwEnSB5KlkSwjEG0wknQ0kr0tyTMYak0LnzxTEDItd0cJD4DuKJEo3tIRTJIO8XR6dV1Wj+8KcJJb" +
            "R4BxEv1GJR3i/WT5fjL9BpKOmlwGQVfoyBK8y05vI07FmVIDxtfpusnnJ/ppi7R8nx65DwTTrtDyyyJp4hKbk6KT2RNcPqJPAMxplt6LSgcC7u5kdLHNXwRL" +
            "45CpGCcor6qoPfmGqjCSWXCSWVhJ5YcW7I6lavV66je1zY0H1A8t/SHYHgdYiczthcAaYnhqEJtjKrI5cueVKzk3xOwgrOfECI/3brs2j3d5yGF9Bxc6asgA" +
            "uhtDK1dY8WcyIF6eUA+DB0YwuOGUXIjBSfQvvA0wUCgJ/HEZgQOcHN5d5Y5bAVSE8Ghj9vheJg+yQPMX07oOstxKQcKuFC4JJVnY9R4b4RqOu9T7Qv6TUBHZ" +
            "Jzhs7zI07lgOp+R5ylSk2u46XMd7KjmKovOpX0lxpp74kS8GF+zEauZhKiPUZwJeO9oh1dLmomVtCA3DngocXwO04Frhk6Ol62Emwn7WoXb+4tdKxhA9fELg" +
            "AQKtlzzEs1idE/uDUclNhhX3gK39CYIHbf11CDbbxhsQPGSbb0LwsM0OQNBv83cg2GJb70IwYNsHIdhqOx9AsM2OfdRYyYyOsLzNtXTul+jiADkWgyGLmlZu" +
            "yJHGqBkyokk6Vc3Ec/CkaOs6Cn+OLodyITN8JFzsMdQ9O5VAW4wEIBLzuBMVgHM8N18VScQweR9pV0A/8MZMREemADZCV4PIEuKSgvWL+JwsQqZVloFKZChk" +
            "EIVYWN4kj/e5eh/J1WxUwfWsIO5A1kmencJbK0zP7pqE0jjPoTjznK5JKIfzhyMmpWI2CcgKH7DgSKEYwFZF3FZJ0ZnJ7rgXyyXhdI4XJsPfFPg7bWLS6PoA" +
            "lXZ/xI5yYq/GKySUh2BKP3G0i1MH1L85em8Kl4lxXQqZAuaNENxns+UQ3G/zu1O4dqx7Urho7HtTuGic+1IIz2LbILjDjj8OwSN23ZMQvMTqn4LgUbthBwSb" +
            "tEQxhcAuWYLgMbtxFwTb7dRuCB63m16E4Am7eS8Ef7RHvQrBk/YRr0PwlD36IDbJPvKTVA3hJ0ksU3eh/A2GDDV1BiMrs9soF75ZWrMk1CiX95EYtFD9K3rp" +
            "Dgw4RH0D7zCl8M2yrw8DidqwbFqtbMawbEYkG5IPuVlWMTvLUoXQUFp0EpsbM5XEDdDFlq6tTEpkJVaNudGaIbdYL0rhcxGFz5RLjse2QHxZEreXAwAqlkgM" +
            "VqohBSvVEIJFR1DqSFlCRyrY3gEzHPF1V5PSThTnLGn8Ds7GLiK5hTeRlEzQRYIqDgRkf1czvcNShWRIiGEZiTJxSIhdXtgeeaOKk0bw0JGNQ23wm7OdSZmg" +
            "LEMKYqFOyV73xAUo/mazPDMKt7ptiEdBlYMWBJF4rFqAlSNhmGehFIwallsFsdbsKugcpNskHZPJdpuf7ESTnSA5Fk2OiWQpkcPK415cTLoXT99rk3Re6Nvf" +
            "CuMZz94KuW/Bp/ZbdA3z1+VWw3JZDcuGFwvvEexS1s/ornePvqi7IXNW5kcrpncncF6SiQ5Vsb147jwvWYV0NHqNAuk4VlW8pKuvxSH1kgkTf12176LulJfy" +
            "GpZf1N3kNQIAaiKg1ug1dU0GINhYyHrCh2/mx/VxepHoytLv6TiSjZ3IIywizy4peHYzupvhq/ma15zilL8Z8GJIASBdPw4SmrH+zMm4ojJnT+8e5TUSeC58" +
            "yLxRKaqB4t6org9Z4pe4DsPFA82HJXH28CqPEFUeIas8orLKIyqrHB2pcnS0ytFQ5UASaok1bzw05NUhpKbRqEObC4hPdnUYqZRNSfjYNRlSoa56qrjOq4eK" +
            "YQ6YRJhohCr8hZIKrldf6Wa0r7f7SO/IYuFlhjCJNm4dEF8AOabh6j8SGZk361DlGOz34yigyd6sQwL1cLRoIHagPtpR6AzVPxbex6X2h78oxnhjSHkfix3j" +
            "Ht2GxcFh82PDjI3eaB4Gt6rStPaFIxLHOkrwTwJZP9phEJakkYelkfzBAQBMjZemFdtYCPCyS029OrHNT0TwWIvvApCasE4A1vQtqkWMlYVXqT8EzcM30lJE" +
            "JV0I/4OBET8YYBVdqr4ySAWkvVKknTpXIqAG3toQ8VMYQUAlQSiG0QwIgaBaM0A2K9wKTmteJ9QsYZlOq+WKzlUGJZE0u9tI/D+q3jPKn58t9c8l+cQiTZHu" +
            "4YXlDQ+oNGFpwwMKLRIn6ixoKpfjyUNtRHERBs9+Sx1v6Mn/GBpC49WRPeC9plfjzyLcIsMBGW5lHeaxZ/1EWWj9fLW6VlX+xrart2nrNOVT9pBGBuOfsaL+" +
            "lvGOobxicIF7P0OGuh8J6mIrmY4XGV1e+DFTYA99wujywrNRjvvV0A7jIHHc3rO1LU0lgbqUA9O/Ytm/aRuPrDLSa7CjfoJ2DB9X2TFMVUjQkP9CS5NgLKgT" +
            "kFxL/0ELnF1qYYIUucH2uh19CfjXhWjpj+gEyc7mWjT14yBVknqn4kqBdWciLyYkfEyh/yuvNw/ND1hhvxp4kJZxtMNJf2L7Trcaou1gQVVmf0AOGs1XSsXf" +
            "1A+jmXVoNHSpss06tLlG4t9qJX7qJ8LofGZHpTB+QvqQTBbXLVUmw1jysDheqzW8Vmt4rdbw9JCfWPuqeZhX9Zi9+qu6kuELOYlyntYVrUO5jKP8cRGndaej" +
            "4uUSE12hX84VfpzyU6RwN9KamelUQ+HxEQFV4FgbSfz0LHIpGDW+m+X4A0TWeUXhbjW8LEFkQN1/mNzqjz/xh3E2en13wrRNoYm1SAjqwSUjS468oPJXa4cr" +
            "YLU2QgH0ggqYPax3s/1aw/7MDurr16qz92vDsvcHpc8ZVvqc4aXP8UuvdZChm+ux1+o3wlxrV8Bcj1cWc+Rg5EzLid01zCziYkcj4wj9syZkKxmHmtBoxRyC" +
            "oNdhs5pr38TdbZCiCt7IaBc9sYMRnRcIHrrEv5gD8nExVwUHehT6eymnZ6KS52rN42dq5Nx7DFKteJ013pXVy/GZrrMuZ3u5PoAXihrNNxCXqROX4nq19lIM" +
            "bB6k+VyPsDbwxaVnRq0NdKTKCbJJJsu/+cxQtJtKbyDuZzj+mEKw8E7JejUmDOOxoLPKWjPRMkF1l6o3ICsJJ6JDuZKH4lPYZ0aHchVHW6NzsHOrqXOvD8N2" +
            "op1rG965bHXnaluWS1DaGMbTc+VlI2uEI/7h3VpVu1tt0K3F6tXoGeQjvVa3xit5lA2/+fdmSyq8DIm7ZMITX+JwJ0lDt+DY1gQTfAS7BlmOOO3zM7lfaCXu" +
            "c0aA+2SE8DnAfMbPa+06qrZ1wnA0Z+vQkKwC6+vQvv3jnJJZpt6h3q0q/2qI2b7fJDbvEk5nu/Cd3GWN8s3jX6GDfJOmkphDu7/5gHqJo2+GYL5jPNSM9+6a" +
            "D0NQ5Ky/mW7E3QLBpY41AMECx94KwULH2QbBZU7sSQgWOfEiBJc7dSUIrnDqyxAsdhqegeBKJ/E8BFc5yRcgWOI0vgzB1U5qP1bkNL3SLIUsg2UUsZQKk6Z3" +
            "G6XC5OndQOVPmd4N9P9pyOIiIdXyPrIa97h4RBYV8ziaMXQ7477xm+5YeVwsc3J2gaGV6cJdeIl28WUUkeRZ5qeek8ktb3cge7zsxT3I2yZv0b2a4y2613C8" +
            "RbfsWZ4NWY9Ynl3KdfjOhUin+K7Oq6NreOsh6RwIG8oklVPgOxQ9icrh64ZlnrkMKFMPaNP6BMqeLK8e0oBASpCpPmSBHiSxM31eErI2IgkWyZqErI2U1cLS" +
            "DMgCVKqfBQuATCmvzs8CpTXhKPV5aODf7DX7WZtE1maRlTonx8LGPmEfy1KG5OE1dYfo2F1Ku2fAqZYhdYT3xIc7qWXm9Ty4ZypEtiZGIUQU2cpfz++MYFt7" +
            "VelBVxhPwdt5VGBgT1WBVt0W2lMFHjP6eHgBnuZjQ7O4fIebbAGvUE7bKw2/BB5qUYPtxEXRBtuiwfJi8kDXy0HTPzxrvhG4GNbDpmCUh9J8h9iw4v5dR7j3" +
            "R9LMCS6TsPuFA2Xq2SzRM2ix3/Dl6BFiGdfCZLUlfynPruA6NTmGbm1tWWosACbCQXJ/4FHfAsAxCIAjGBEYDhTv1xJVdaiZN/S34AyPXUvA5FGOl5xfB7Dk" +
            "eo4Atwpfu4GjocyNXLEA1DyjKzZXbuJ4wzmQFDGudOt6rPGJCpWj/GZOln8Q5v+58N38wxw9pYvYBzz/PkU7IVPXZl4bqYSOq4nvUcfz9wfg1icaEIJLU2Uo" +
            "cSfP9/NAfFFE+BopCb/tF6cClIR2n6thmO7nZOfbeR/PxVonxtSu+3jnA3yq0vUA79DiJ39deV4/a7Y6V1X+RYOhULnyNEeU9lwklf4Tu/p93DvPO+qtowDl" +
            "cbTbRyGdQ1yud3n2Xa7k9/El6Iwnv03NP8iXuV+Pk4LBA9iCi/bkXuHZV0QmqXpHL0piAef38xmDnft4W9c+3rkfgv08N5+Xs/M5Els9qJncqwaNeNJRN0Ej" +
            "7mXavaPQNFi/b1Sx8KBGLAvpXskmrut+NdgiUHgrFF6aOV5a6LSg44MhViZRH+xaqLYVqsW1V8b7VQfRQsQ11grxB9KDyacIdyrgiAjcqeQoW6EFZUd9BIJd" +
            "jvboKNEtQAPkLR7BaGyYMWN3cUnj14nhuke4b3iAl3yHM0Kxj8xFSOeUo5/t3Qk4qge0kigUTYuL6H0S5i03h7fP4Th5nQ+i7K7rQZ7bwiFfdgtX/TbUQyGy" +
            "39Du81iA8y0bhkUIBTlUiiPD3ABehJRroB6KqFz+PrHpBCotAYdMRGmpWMG6gAgX6P6SlTLeETVwhF6dVImlq8M71F/NUeehztxKQWgVSUMf1qbeoZyvs1ji" +
            "aS3Ei1YRZH/KGeYxTQB4sZXKUsbfNgNh+nDURl4qQbdwCEhqykz4wterQ/rb14VbGaW/uYCwQhcuciuJBKkShloEQ3HgOhWhKVeJUlqVKCVm/JLM6N8haQnQ" +
            "Sw79RL54XDCYMEUMfesM6ckger9P8+mAidb0e0YIufqrTdq9mvK0aQnEazXBgTIn8fougJWtyhpOek27OVkVctRrWsvxzsdpJszI7GEzsmO4D7taMyK8NUbd" +
            "M1YYRKPYIMTaNbqmUhhd4+Tg/fXyiD4xVIQ0fanhEdJelAYITZwd7aIL5V0rlYcxFNz8kFDk7InclSnv09F8JBcvyGydUHscAac/58/q26oyyM3oIAIOi4O4" +
            "hw6cZ+nA+RkH3H6AbsB8sXpXzrhQlWCzB/d0IPSmq9TFuS8WqC6R8LHoGqDXd49niL1LXdaRBKxGvVGc/RT2lEZtrR7hXpqCqSIvVShs4AIICO4hUaXTdUWq" +
            "EbDCHRzI5/ydPL3WSV/FvqOlR7Vv5Bp5eREbIb1CT6E30iH/0itxs83vqbzs77maaKXi5lJC+1yuQmWh8be8gNb2qcd58vpEDrkEKtPk+BbtmJSbh+U47fO4" +
            "etwMAsMihWNK4+EbcgNqrobvfSqKsI6oDlGM1qSzJpIgj5tu8pc/4O83cQ/5ANdnoAl4bmtl+lZMr6N+4vVAuUu4xJzUGeI4gMd4+Fg3I3sJ1xIfqdE2Q6lJ" +
            "wtjHuKMnJo2ZSTLfhgKXUEuS6HDLbXWPDd7RWN6uBc7OyGS78qLIKa6zPhI9DaKNGVEcJUxyyeUI3igpH6a4xjKZ11gmq6rp0u1sf6poRkhBSZhZQ50bgjoT" +
            "WGc0OsU9ZV2jP82JitIryMuIJheZjyNaSJpcSeGzHYLP5f6AlePr+uwfuFY5WcnsANflM286x28tAPxG2iopOrzlBykfwMRlvtSFjQFUSfWTkXlKfI73Zsuv" +
            "sObG7F9VTbrxE9We5K87jAl1J1uIc8SqaMW5rwZXSD+f+ulQh/aWMWg+byp38wPmXew+ptzDU68C7GlV4OREhZRVgnK+OYLt3sLRzzNAKMAPbuVoFg7osU3Q" +
            "yulQbuNKDAbyea7EW5UXuFLXihpV9Un0U9cwHnnpgGsDSEtCpnUc78oDkJbiyoW66sSeA0Rjp8Q0d2s7Ac/co+0U5ttdg5r/5hltJ3mhwffP0fMLwbsXKfWl" +
            "IP4yxfcGpeyj+Gscf//E/VxDzH+aGaTNCp7uo9z30+8DfOf3lJ1wiMLf0TtxUezXsvs1Jff57OeV/D9JvZc8ImMIIo4BJObYvJs9Bu2UfuGotjMLuth5u+4e" +
            "ef7teuda3R1z/lq9c52eO8SAYD/GZS7L/MRV29omHmLW+ev0zvV6eo99/nq9c4OeHrTP36B3btRRg9TVXWOqcf5GvfMOPbdDnbhDVc6/Q++8lOcmZEbhf8jy" +
            "Bv1XJk6wzr+Udy7g6Q3O+QsQqzsS1dSU7/7y3J7ffu8Xv+n5daGru+fffz1tRs+vlVPgxf8Hf7yd8g==";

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
