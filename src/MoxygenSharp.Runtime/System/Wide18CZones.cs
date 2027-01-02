using DT = global::System.DateTime;

namespace Apex.System;

public partial class TimeZone
{
    // Short zone names the platform prints for the "z" pattern: standard[/daylight]=zones.
    private static readonly Dictionary<string, string[]> ShortNames = """
LINT=Pacific/Kiritimati;
CHAST/CHADT=Pacific/Chatham;
NZST/NZDT=Antarctica/McMurdo,Pacific/Auckland,NST,NZ;
WSST=Pacific/Apia,MIT;
TKT=Pacific/Fakaofo;
PHOT=Pacific/Kanton;
TOT=Pacific/Tongatapu;
ANAT=Asia/Anadyr;
PETT=Asia/Kamchatka;
FJT=Pacific/Fiji;
TVT=Pacific/Funafuti;
MHT=Pacific/Kwajalein,Pacific/Majuro;
NRT=Pacific/Nauru;
NFT/NFST=Pacific/Norfolk;
GILT=Pacific/Tarawa;
WAKT=Pacific/Wake;
WFT=Pacific/Wallis;
AEST/AEDT=Antarctica/Macquarie,Australia/Currie,Australia/Hobart,Australia/Melbourne,Australia/Sydney,AET;
MAGT=Asia/Magadan;
SAKT=Asia/Sakhalin;
SRET=Asia/Srednekolymsk;
LHST/LHDT=Australia/Lord_Howe;
BST=Pacific/Bougainville;
VUT=Pacific/Efate;
SBT=Pacific/Guadalcanal,SST;
KOST=Pacific/Kosrae;
NCT=Pacific/Noumea;
PONT=Pacific/Pohnpei;
ACST/ACDT=Australia/Adelaide,Australia/Broken_Hill;
DDUT=Antarctica/DumontDUrville;
VLAT=Asia/Ust-Nera,Asia/Vladivostok;
AEST=Australia/Brisbane,Australia/Lindeman;
ChST=Pacific/Guam,Pacific/Saipan;
PGT=Pacific/Port_Moresby;
CHUT=Pacific/Truk;
ACST=Australia/Darwin,ACT;
YAKT=Asia/Chita,Asia/Khandyga,Asia/Yakutsk;
TLT=Asia/Dili;
WIT=Asia/Jayapura;
KST=Asia/Seoul,ROK;
JST=Asia/Tokyo,JST,Japan;
PWT=Pacific/Palau;
ACWST=Australia/Eucla;
AWST=Antarctica/Casey,Australia/Perth;
BNT=Asia/Brunei;
CHOT=Asia/Choibalsan;
HKT=Asia/Hong_Kong,Hongkong;
IRKT=Asia/Irkutsk;
MYT=Asia/Kuala_Lumpur,Asia/Kuching;
CST=Asia/Macau,Asia/Shanghai,Asia/Taipei,America/Bahia_Banderas,America/Belize,America/Chihuahua,America/Costa_Rica,America/El_Salvador,America/Guatemala,America/Managua,America/Merida,America/Mexico_City,America/Monterrey,America/Regina,America/Swift_Current,America/Tegucigalpa,CTT,PRC;
WITA=Asia/Makassar;
PST=Asia/Manila,Pacific/Pitcairn;
SGT=Asia/Singapore,Singapore;
ULAT=Asia/Ulaanbaatar;
DAVT=Antarctica/Davis;
ICT=Asia/Bangkok,Asia/Ho_Chi_Minh,Asia/Phnom_Penh,Asia/Vientiane,VST,Asia/Saigon;
GMT+07:00=Asia/Barnaul,Asia/Tomsk;
HOVT=Asia/Hovd;
WIB=Asia/Jakarta,Asia/Pontianak;
KRAT=Asia/Krasnoyarsk,Asia/Novokuznetsk;
NOVT=Asia/Novosibirsk;
CXT=Indian/Christmas;
MMT=Asia/Yangon,Asia/Rangoon;
CCT=Indian/Cocos;
KGT=Asia/Bishkek;
BDT=Asia/Dhaka,BST;
OMST=Asia/Omsk;
BTT=Asia/Thimphu;
XJT=Asia/Urumqi;
IOT=Indian/Chagos;
NPT=Asia/Kathmandu,Asia/Katmandu;
IST=Asia/Colombo,Asia/Kolkata,IST,Asia/Calcutta;
MAWT=Antarctica/Mawson;
VOST=Antarctica/Vostok;
ALMT/ALMT=Asia/Almaty;
AQTT=Asia/Aqtau,Asia/Aqtobe;
TMT=Asia/Ashgabat;
GMT+05:00=Asia/Atyrau;
TJT=Asia/Dushanbe;
PKT=Asia/Karachi,PLT;
ORAT=Asia/Oral;
QOST/QOST=Asia/Qostanay;
QYZT=Asia/Qyzylorda;
UZT=Asia/Samarkand,Asia/Tashkent;
YEKT=Asia/Yekaterinburg;
TFT=Indian/Kerguelen;
MVT=Indian/Maldives;
AFT=Asia/Kabul;
AZT=Asia/Baku;
GST=Asia/Dubai,Asia/Muscat,Atlantic/South_Georgia;
GET=Asia/Tbilisi;
AMT=Asia/Yerevan,America/Boa_Vista,America/Campo_Grande,America/Cuiaba,America/Manaus,America/Porto_Velho,NET;
GMT+04:00=Europe/Astrakhan,Europe/Saratov,Europe/Ulyanovsk;
SAMT=Europe/Samara;
SCT=Indian/Mahe;
MUT=Indian/Mauritius;
RET=Indian/Reunion;
EAT=Africa/Addis_Ababa,Africa/Asmera,Africa/Dar_es_Salaam,Africa/Djibouti,Africa/Kampala,Africa/Mogadishu,Africa/Nairobi,Indian/Antananarivo,Indian/Comoro,Indian/Mayotte,EAT;
SYOT=Antarctica/Syowa;
AST=Asia/Aden,Asia/Baghdad,Asia/Bahrain,Asia/Kuwait,Asia/Qatar,Asia/Riyadh,America/Anguilla,America/Antigua,America/Aruba,America/Barbados,America/Blanc-Sablon,America/Curacao,America/Dominica,America/Grenada,America/Guadeloupe,America/Kralendijk,America/Lower_Princes,America/Marigot,America/Martinique,America/Montserrat,America/Port_of_Spain,America/Puerto_Rico,America/Santo_Domingo,America/St_Barthelemy,America/St_Kitts,America/St_Lucia,America/St_Thomas,America/St_Vincent,America/Tortola,PRT;
EET=Asia/Amman,Africa/Tripoli,Europe/Kaliningrad;
TRT=Europe/Istanbul,Turkey;
MSK=Europe/Kirov,Europe/Minsk,Europe/Moscow,Europe/Volgograd;
CAT=Africa/Blantyre,Africa/Bujumbura,Africa/Gaborone,Africa/Harare,Africa/Juba,Africa/Khartoum,Africa/Kigali,Africa/Lubumbashi,Africa/Lusaka,Africa/Maputo,CAT;
EET/EEST=Africa/Cairo,Asia/Beirut,Asia/Famagusta,Asia/Gaza,Asia/Hebron,Asia/Nicosia,Europe/Athens,Europe/Bucharest,Europe/Chisinau,Europe/Helsinki,Europe/Kyiv,Europe/Mariehamn,Europe/Riga,Europe/Sofia,Europe/Tallinn,Europe/Uzhgorod,Europe/Vilnius,Europe/Zaporozhye,ART,Europe/Kiev,Egypt,EET;
SAST=Africa/Johannesburg,Africa/Maseru,Africa/Mbabane;
WAT=Africa/Windhoek,Africa/Bangui,Africa/Brazzaville,Africa/Douala,Africa/Kinshasa,Africa/Lagos,Africa/Libreville,Africa/Luanda,Africa/Malabo,Africa/Ndjamena,Africa/Niamey,Africa/Porto-Novo;
IST/IDT=Asia/Jerusalem,Israel;
CET=Africa/Algiers,Africa/Tunis;
CET/CEST=Africa/Ceuta,Arctic/Longyearbyen,Europe/Amsterdam,Europe/Andorra,Europe/Belgrade,Europe/Berlin,Europe/Bratislava,Europe/Brussels,Europe/Budapest,Europe/Busingen,Europe/Copenhagen,Europe/Gibraltar,Europe/Ljubljana,Europe/Luxembourg,Europe/Madrid,Europe/Malta,Europe/Monaco,Europe/Oslo,Europe/Paris,Europe/Podgorica,Europe/Prague,Europe/Rome,Europe/San_Marino,Europe/Sarajevo,Europe/Skopje,Europe/Stockholm,Europe/Tirane,Europe/Vaduz,Europe/Vatican,Europe/Vienna,Europe/Warsaw,Europe/Zagreb,Europe/Zurich,ECT,Poland,CET;
GMT=Africa/Abidjan,Africa/Accra,Africa/Bamako,Africa/Banjul,Africa/Bissau,Africa/Conakry,Africa/Dakar,Africa/Freetown,Africa/Lome,Africa/Monrovia,Africa/Nouakchott,Africa/Ouagadougou,Africa/Sao_Tome,America/Danmarkshavn,Atlantic/Reykjavik,Atlantic/St_Helena,GMT,Etc/GMT,Greenwich;
WEST=Africa/Casablanca,Africa/El_Aaiun;
UTC/CEST=Antarctica/Troll;
WET/WEST=Atlantic/Canary,Atlantic/Faroe,Atlantic/Madeira,Europe/Lisbon,WET;
GMT/IST=Europe/Dublin,Eire;
GMT/BST=Europe/Guernsey,Europe/Isle_of_Man,Europe/Jersey,Europe/London,GB;
AZOT/AZOST=Atlantic/Azores;
CVT=Atlantic/Cape_Verde;
FNT=America/Noronha;
WGT/WGST=America/Nuuk;
EGT=America/Scoresbysund;
BRT=America/Araguaina,America/Bahia,America/Belem,America/Fortaleza,America/Maceio,America/Recife,America/Santarem,America/Sao_Paulo,BET;
ART=America/Argentina/Buenos_Aires,America/Argentina/Catamarca,America/Argentina/Cordoba,America/Argentina/Jujuy,America/Argentina/La_Rioja,America/Argentina/Mendoza,America/Argentina/Rio_Gallegos,America/Argentina/Salta,America/Argentina/San_Juan,America/Argentina/San_Luis,America/Argentina/Tucuman,America/Argentina/Ushuaia,AGT,America/Buenos_Aires;
PYT/PYST=America/Asuncion;
GFT=America/Cayenne;
PMST/PMDT=America/Miquelon;
UYT=America/Montevideo;
SRT=America/Paramaribo;
GMT-03:00=America/Punta_Arenas;
CLT/CLST=America/Santiago;
CLT=Antarctica/Palmer;
ROTT=Antarctica/Rothera;
FKT=Atlantic/Stanley;
NST/NDT=America/St_Johns,CNT;
VET=America/Caracas;
AST/ADT=America/Glace_Bay,America/Goose_Bay,America/Halifax,America/Moncton,America/Thule,Atlantic/Bermuda;
GYT=America/Guyana;
BOT=America/La_Paz;
COT=America/Bogota;
EST=America/Cancun,America/Cayman,America/Coral_Harbour,America/Jamaica,America/Panama,EST;
EST/EDT=America/Detroit,America/Grand_Turk,America/Indiana/Indianapolis,America/Indiana/Marengo,America/Indiana/Petersburg,America/Indiana/Vevay,America/Indiana/Vincennes,America/Indiana/Winamac,America/Iqaluit,America/Kentucky/Louisville,America/Kentucky/Monticello,America/Montreal,America/Nassau,America/New_York,America/Nipigon,America/Pangnirtung,America/Port-au-Prince,America/Thunder_Bay,America/Toronto,IET,US/Eastern,Canada/Eastern,EST5EDT,America/Indianapolis;
ACT=America/Eirunepe,America/Rio_Branco;
ECT=America/Guayaquil;
PET=America/Lima;
CST/CDT=America/Rainy_River,America/Winnipeg,America/Chicago,America/Indiana/Knox,America/Indiana/Tell_City,America/Matamoros,America/Menominee,America/North_Dakota/Beulah,America/North_Dakota/Center,America/North_Dakota/New_Salem,America/Rankin_Inlet,America/Resolute,CST,US/Central,Canada/Central,CST6CDT,Cuba;
EAST/EASST=Pacific/Easter;
MST/MDT=America/Edmonton,America/Inuvik,America/Ojinaga,America/Yellowknife,America/Boise,America/Cambridge_Bay,America/Denver,US/Mountain,Canada/Mountain,MST7MDT,Navajo;
GALT=Pacific/Galapagos;
MST=America/Creston,America/Dawson,America/Dawson_Creek,America/Fort_Nelson,America/Hermosillo,America/Mazatlan,America/Phoenix,America/Whitehorse,MST,PNT,US/Arizona;
PST/PDT=America/Vancouver,America/Los_Angeles,America/Santa_Isabel,America/Tijuana,PST,US/Pacific,Canada/Pacific,PST8PDT;
AKST/AKDT=America/Anchorage,America/Juneau,America/Metlakatla,America/Nome,America/Sitka,America/Yakutat,AST,US/Alaska;
GAMT=Pacific/Gambier;
MART=Pacific/Marquesas;
HAST/HADT=America/Adak;
HST=Pacific/Honolulu,HST,US/Hawaii;
HAST=Pacific/Johnston;
CKT=Pacific/Rarotonga;
TAHT=Pacific/Tahiti;
SST=Pacific/Midway,Pacific/Pago_Pago;
NUT=Pacific/Niue;
MET/MEST=MET;
IRST=Iran;
UTC=Etc/UTC,Universal,Zulu
""".Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .SelectMany(g => g.Split('=') is var p ? p[1].Split(',').Select(z => (z, p[0].Split('/'))) : default).ToDictionary(x => x.z, x => x.Item2);

    // Legacy ids that newer time zone databases drop.
    private static readonly Dictionary<string, string> Aliases = "Asia/Calcutta=Asia/Kolkata Europe/Kiev=Europe/Kyiv America/Indianapolis=America/Indiana/Indianapolis IST=Asia/Kolkata Asia/Katmandu=Asia/Kathmandu Asia/Saigon=Asia/Ho_Chi_Minh Asia/Rangoon=Asia/Yangon America/Buenos_Aires=America/Argentina/Buenos_Aires America/Louisville=America/Kentucky/Louisville PST=America/Los_Angeles CST=America/Chicago JST=Asia/Tokyo CTT=Asia/Shanghai AET=Australia/Sydney NST=Pacific/Auckland MST=America/Phoenix EST=America/Panama HST=Pacific/Honolulu BST=Asia/Dhaka VST=Asia/Ho_Chi_Minh PLT=Asia/Karachi NET=Asia/Yerevan EAT=Africa/Nairobi CAT=Africa/Maputo ECT=Europe/Paris ART=Africa/Cairo BET=America/Sao_Paulo AGT=America/Argentina/Buenos_Aires CNT=America/St_Johns PRT=America/Puerto_Rico IET=America/Indiana/Indianapolis PNT=America/Phoenix AST=America/Anchorage MIT=Pacific/Apia SST=Pacific/Guadalcanal ACT=Australia/Darwin US/Pacific=America/Los_Angeles US/Eastern=America/New_York US/Central=America/Chicago US/Mountain=America/Denver NZ=Pacific/Auckland Pacific/Truk=Pacific/Chuuk ROK=Asia/Seoul Japan=Asia/Tokyo Hongkong=Asia/Hong_Kong PRC=Asia/Shanghai Singapore=Asia/Singapore Africa/Asmera=Africa/Asmara Turkey=Europe/Istanbul Europe/Uzhgorod=Europe/Kyiv Europe/Zaporozhye=Europe/Kyiv Egypt=Africa/Cairo Israel=Asia/Jerusalem Poland=Europe/Warsaw Greenwich=Etc/UTC Eire=Europe/Dublin GB=Europe/London Canada/Eastern=America/Toronto Canada/Central=America/Winnipeg Cuba=America/Havana Canada/Mountain=America/Edmonton Navajo=America/Denver US/Arizona=America/Phoenix Canada/Pacific=America/Vancouver US/Alaska=America/Anchorage US/Hawaii=Pacific/Honolulu Iran=Asia/Tehran Universal=Etc/UTC Zulu=Etc/UTC".Split(' ').Select(a => a.Split('=')).ToDictionary(a => a[0], a => a[1]);

    private static TimeZoneInfo ResolveKnown(string id)
    {
        // Java knows no Windows zone names.
        if (id.Contains(' ')) return null;
        try
        {
            // Prefer the current id: a Windows round trip can lose daylight saving rules.
            if (Aliases.TryGetValue(id, out var current) && TimeZoneInfo.TryFindSystemTimeZoneById(current, out var direct) && !TimeZoneInfo.TryFindSystemTimeZoneById(id, out _)) return direct;
            var found = Resolve(id);
            if (found != null || !Aliases.ContainsKey(id)) return found;
        }
        catch (global::System.Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException) { }
        if (!Aliases.TryGetValue(id, out var alias)) return null;
        try { return Resolve(alias); }
        catch (global::System.Exception e) when (e is TimeZoneNotFoundException or InvalidTimeZoneException) { return null; }
    }

    internal string ShortName(DT utc)
    {
        if (!ShortNames.TryGetValue(id, out var names)) return null;
        if (names.Length == 1) return names[0];
        var year = global::System.Math.Clamp(utc.Year, 1, 9999);
        var low = OffsetAt(new DT(year, 1, 15));
        var mid = OffsetAt(new DT(year, 7, 15));
        if (mid < low) low = mid;
        return OffsetAt(utc) > low ? names[1] : names[0];
    }
}
