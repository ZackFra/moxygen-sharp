using System.Xml.Linq;

namespace Apex.System;

// Opt-in State and Country/Territory picklists, enabled by Address settings
// metadata or MOXYGEN_STATE_COUNTRY_PICKLISTS=1.
public static partial class StateCountryPicklists
{
    private sealed class Entry
    {
        public string Code, Name, Label;
        public bool Active = true, Visible = true, Default;
        public readonly global::System.Collections.Generic.List<Entry> States = new();
        public bool Listed => Active && Visible;
        public bool Matches(string text) => Same(Name, text) || Same(Label, text);
    }

    private sealed class Table
    {
        public Entry[] Countries;
        public Entry Default;
        public Schema.PicklistEntry[] CountryEntries, StateEntries;
        public int[] StateIndexes;
    }

    private static Table table = Environment.GetEnvironmentVariable("MOXYGEN_STATE_COUNTRY_PICKLISTS") is "1" or "true" ? Build(null) : null;
    private static readonly Dictionary<string, string[]> Prefixes = new(StringComparer.OrdinalIgnoreCase);

    public static bool Enabled => table != null;

    public static void Register(string xml) => table = Build(string.IsNullOrWhiteSpace(xml) ? null : XDocument.Parse(xml).Root);

    private static bool Same(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

    private static Table Build(XElement root)
    {
        var countries = new global::System.Collections.Generic.List<Entry>();
        foreach (var line in Data.Split('\n'))
        {
            var parts = line.Trim().Split('|');
            var e = new Entry { Code = parts[0], Name = parts[1], Label = parts[1] };
            if (line.StartsWith(' ')) countries[^1].States.Add(e); else countries.Add(e);
        }

        static IEnumerable<XElement> Kids(XElement x, string n) => x?.Elements().Where(k => k.Name.LocalName == n) ?? Enumerable.Empty<XElement>();
        static string Get(XElement x, string n) => Kids(x, n).FirstOrDefault()?.Value.Trim() is { Length: > 0 } v ? v : null;
        static Entry Merge(global::System.Collections.Generic.List<Entry> list, XElement x)
        {
            var code = Get(x, "isoCode");
            if (code == null) return null;
            var e = list.FirstOrDefault(i => Same(i.Code, code));
            if (e == null) list.Add(e = new Entry { Code = code, Name = code, Label = code });
            e.Label = Get(x, "label") ?? Get(x, "integrationValue") ?? e.Label;
            e.Name = Get(x, "integrationValue") ?? Get(x, "label") ?? e.Name;
            e.Active = !Same(Get(x, "active"), "false");
            e.Visible = !Same(Get(x, "visible"), "false");
            e.Default = Same(Get(x, "orgDefault"), "true");
            return e;
        }

        foreach (var x in Kids(Kids(root, "countriesAndStates").FirstOrDefault(), "countries"))
            if (Merge(countries, x) is { } c)
                foreach (var s in Kids(x, "states")) Merge(c.States, s);

        var t = new Table { Countries = countries.Where(c => c.Active).ToArray() };
        t.Default = t.Countries.FirstOrDefault(c => c.Default);
        var listed = t.Countries.Where(c => c.Listed).ToArray();
        t.CountryEntries = listed.Select(c => new Schema.PicklistEntry(c.Code, c.Label, true, c.Default)).ToArray();
        var states = listed.SelectMany((c, i) => c.States.Where(s => s.Listed).Select(s => (s, i))).ToArray();
        t.StateIndexes = states.Select(p => p.i).ToArray();
        t.StateEntries = states.Select(p => new Schema.PicklistEntry(p.s.Code, p.s.Label, true, false, DependentPicklistRuntime.EncodeValidFor(new List<int> { p.i }, listed.Length))).ToArray();
        return t;
    }

    // Address prefixes of an object, such as "Billing" on Account or "" on Lead.
    private static string[] For(string o)
    {
        if (o == null || o.Contains("__") || o.EndsWith("ChangeEvent", StringComparison.OrdinalIgnoreCase)) return Array.Empty<string>();
        lock (Prefixes)
        {
            if (Prefixes.TryGetValue(o, out var hit)) return hit;
            if (!SchemaCatalog.Contains(o)) return Array.Empty<string>();
            var map = SchemaCatalog.GetType(o).getDescribe().fields.getMap();
            var found = new global::System.Collections.Generic.List<string>();
            foreach (var f in map.Values.Select(v => v.getDescribe().Definition))
            {
                if (f.Name == null || !f.Name.EndsWith("CountryCode", StringComparison.Ordinal) || f.Type != DisplayType.PICKLIST) continue;
                var p = f.Name[..^"CountryCode".Length];
                if (map.containsKey(p + "StateCode") && map.containsKey(p + "Country") && map.containsKey(p + "State")) found.Add(p);
            }
            return Prefixes[o] = found.ToArray();
        }
    }

    // 1 for a country code field, 2 for a state code field, else 0.
    internal static int Kind(FieldDef f, out string prefix)
    {
        if (CustomKind(f, out prefix) is > 0 and var custom) return custom;
        if (table == null || f.Type != DisplayType.PICKLIST || f.Name == null || !f.Name.EndsWith("Code", StringComparison.Ordinal)) return 0;
        var kind = f.Name.EndsWith("CountryCode", StringComparison.Ordinal) ? 1 : f.Name.EndsWith("StateCode", StringComparison.Ordinal) ? 2 : 0;
        if (kind == 0) return 0;
        prefix = f.Name[..^(kind == 1 ? 11 : 9)];
        return For(f.ObjectName).Contains(prefix) ? kind : 0;
    }

    internal static List<Schema.PicklistEntry> Values(int kind) => new(kind == 1 ? Lists.CountryEntries : Lists.StateEntries);
    internal static string DefaultCode => table?.Default?.Code;

    internal static List<int> ValidFor(string code)
    {
        var t = Lists;
        var result = new List<int>();
        for (var i = 0; i < t.StateEntries.Length; i++)
            if (Same(t.StateEntries[i].getValue(), code)) result.add(t.StateIndexes[i]);
        return result;
    }

    internal static bool Applies(SObject r) => table != null && r != null && For(r.ApiName).Length > 0;

    private static string Text(SObject r, string f) => Convert.ToString(r?.GetStoredField(f))?.Trim() is { Length: > 0 } s ? s : null;

    // Inserts carry synced values and the org default into before triggers.
    internal static void PrepareInsert(List<SObject> records)
    {
        if (table == null || records == null) return;
        foreach (var r in records)
            if (Applies(r) && r.Id == null)
                foreach (var p in For(r.ApiName)) Sync(r, null, p, true);
    }

    internal static void Check(SObject r, SObject prior, List<Database.Error> errors)
    {
        if (!Applies(r)) return;
        foreach (var p in For(r.ApiName))
            if (Sync(r, prior, p, false) is { } e) errors.add(e);
    }

    private static Database.Error Error(string field, string message)
    {
        var e = new Database.Error { statusCode = "FIELD_INTEGRITY_EXCEPTION", message = message };
        e.AddField(field);
        return e;
    }

    private static readonly global::System.Runtime.CompilerServices.ConditionalWeakTable<SObject, Dictionary<string, string[]>> Prepared = new();

    private static Database.Error Sync(SObject r, SObject prior, string p, bool prepare)
    {
        string cc = p + "CountryCode", cn = p + "Country", sc = p + "StateCode", sn = p + "State";
        string countryCode = Text(r, cc), countryName = Text(r, cn), stateCode = Text(r, sc), stateName = Text(r, sn);
        bool Changed(string f) => r.isSet(f) && (prior == null ? Text(r, f) != null : !Same(Text(r, f), Text(prior, f)));
        bool cCode = Changed(cc), cName = Changed(cn), sCode = Changed(sc), sName = Changed(sn);
        // A before-insert trigger may edit one side of a pair synced earlier.
        if (!prepare && prior == null && Prepared.TryGetValue(r, out var seen) && seen.TryGetValue(p, out var was))
        {
            if (!Same(countryCode, was[0]) && Same(countryName, was[1])) { cCode = true; cName = false; }
            else if (!Same(countryName, was[1]) && Same(countryCode, was[0])) { cName = true; cCode = false; }
            if (!Same(stateCode, was[2]) && Same(stateName, was[3])) { sCode = true; sName = false; }
            else if (!Same(stateName, was[3]) && Same(stateCode, was[2])) { sName = true; sCode = false; }
            else if ((cCode || cName) && (!Same(countryCode, was[0]) || !Same(countryName, was[1])) && Same(stateCode, was[2]) && Same(stateName, was[3])) sName = stateCode == null && stateName != null;
        }

        if (prepare && table.Default != null && countryCode == null && countryName == null && r.ApiName != "User")
        {
            countryCode = table.Default.Code;
            cCode = true;
        }
        if (!cCode && !cName && !sCode && !sName) return null;

        var countries = table.Countries;
        Entry country;
        if (cCode)
        {
            country = countryCode == null ? null : countries.FirstOrDefault(c => Same(c.Code, countryCode));
            if (countryCode != null && country == null) return Error(cc, "There's a problem with this country, even though it may appear correct. Please select a country/territory from the list of valid countries.");
            if (cName && countryName != null && country != null && !country.Matches(countryName) && !Same(country.Code, countryName))
                return Error(cc, "Mismatched integration value and ISO code for field " + cc + ". Correct the value and try again.");
        }
        else if (cName)
        {
            country = countryName == null ? null : countries.FirstOrDefault(c => c.Matches(countryName)) ?? countries.FirstOrDefault(c => Same(c.Code, countryName));
            if (countryName != null && country == null) return Error(cn, "There's a problem with this country, even though it may appear correct. Please select a country/territory from the list of valid countries.");
        }
        else
        {
            var old = Text(prior, cc);
            country = old == null ? null : countries.FirstOrDefault(c => Same(c.Code, old));
        }

        var states = country?.States.Where(s => s.Active).ToArray() ?? Array.Empty<Entry>();
        Entry state = null;
        var keepText = false;
        if (!sCode && !sName)
        {
            stateCode = Text(prior, sc);
            stateName = Text(prior, sn);
        }
        var byCode = sCode || !sName && stateCode != null;
        var given = byCode ? stateCode : stateName;
        var field = byCode ? sc : sn;
        if (given != null)
        {
            if (country == null) return Error(field, "A country/territory must be specified before specifying a state value for field: " + field);
            if (byCode)
            {
                state = states.FirstOrDefault(s => Same(s.Code, given));
                if (state == null) return Error(field, "There's a problem with this state, even though it may appear correct. Please select a state from the list of valid states.");
                if (sName && stateName != null && !state.Matches(stateName) && !Same(state.Code, stateName))
                    return Error(sc, "Mismatched integration value and ISO code for field " + sc + ". Correct the value and try again.");
            }
            else
            {
                state = states.FirstOrDefault(s => s.Matches(given)) ?? states.FirstOrDefault(s => Same(s.Code, given));
                // Countries without a state list keep free text.
                if (state == null && states.Length > 0) return Error(field, "There's a problem with this state, even though it may appear correct. Please select a state from the list of valid states.");
                keepText = state == null;
            }
        }

        void Put(string f, string v) { if (v != null || r.isSet(f) || Text(prior, f) != null) r.PutInternal(f, v); }
        Put(cc, country?.Code);
        Put(cn, country?.Name);
        Put(sc, state?.Code);
        Put(sn, keepText ? stateName : state?.Name);
        if (prepare) Prepared.GetOrCreateValue(r)[p] = new[] { Text(r, cc), Text(r, cn), Text(r, sc), Text(r, sn) };
        return null;
    }

    // Country and region data from country-region-data 4.2.0 (https://github.com/country-regions/country-region-data).
    // The MIT License (MIT)
    //
    // Copyright (c) 2022 Benjamin Keen
    //
    // Permission is hereby granted, free of charge, to any person obtaining a copy
    // of this software and associated documentation files (the "Software"), to deal
    // in the Software without restriction, including without limitation the rights
    // to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
    // copies of the Software, and to permit persons to whom the Software is
    // furnished to do so, subject to the following conditions:
    //
    // The above copyright notice and this permission notice shall be included in all
    // copies or substantial portions of the Software.
    //
    // THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
    // IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
    // FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
    // AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
    // LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
    // OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
    // SOFTWARE.
    private const string Data = """
AD|Andorra
AE|United Arab Emirates
AF|Afghanistan
AG|Antigua and Barbuda
AI|Anguilla
AL|Albania
AM|Armenia
AO|Angola
AQ|Antarctica
AR|Argentina
AS|American Samoa
AT|Austria
AU|Australia
 ACT|Australian Capital Territory
 NSW|New South Wales
 NT|Northern Territory
 QLD|Queensland
 SA|South Australia
 TAS|Tasmania
 VIC|Victoria
 WA|Western Australia
AW|Aruba
AX|Åland Islands
AZ|Azerbaijan
BA|Bosnia and Herzegovina
BB|Barbados
BD|Bangladesh
BE|Belgium
BF|Burkina Faso
BG|Bulgaria
BH|Bahrain
BI|Burundi
BJ|Benin
BL|Saint Barthélemy
BM|Bermuda
BN|Brunei Darussalam
BO|Bolivia
BQ|Bonaire, Sint Eustatius and Saba
BR|Brazil
 AC|Acre
 AL|Alagoas
 AP|Amapá
 AM|Amazonas
 BA|Bahia
 CE|Ceará
 DF|Distrito Federal
 ES|Espírito Santo
 GO|Goiás
 MA|Maranhão
 MT|Mato Grosso
 MS|Mato Grosso do Sul
 MG|Minas Gerais
 PA|Pará
 PB|Paraíba
 PR|Paraná
 PE|Pernambuco
 PI|Piauí
 RJ|Rio de Janeiro
 RN|Rio Grande do Norte
 RS|Rio Grande do Sul
 RO|Rondônia
 RR|Roraima
 SC|Santa Catarina
 SP|São Paulo
 SE|Sergipe
 TO|Tocantins
BS|Bahamas
BT|Bhutan
BV|Bouvet Island
BW|Botswana
BY|Belarus
BZ|Belize
CA|Canada
 AB|Alberta
 BC|British Columbia
 MB|Manitoba
 NB|New Brunswick
 NL|Newfoundland and Labrador
 NT|Northwest Territories
 NS|Nova Scotia
 NU|Nunavut
 ON|Ontario
 PE|Prince Edward Island
 QC|Quebec
 SK|Saskatchewan
 YT|Yukon
CC|Cocos (Keeling) Islands
CD|Congo, the Democratic Republic of the (Kinshasa)
CF|Central African Republic
CG|Congo, Republic of the (Brazzaville)
CH|Switzerland
CI|Côte d'Ivoire, Republic of
CK|Cook Islands
CL|Chile
CM|Cameroon
CN|China
 AH|Anhui
 BJ|Beijing
 CQ|Chongqing
 FJ|Fujian
 GS|Gansu
 GD|Guangdong
 GX|Guangxi
 GZ|Guizhou
 HI|Hainan
 HE|Hebei
 HL|Heilongjiang
 HA|Henan
 HB|Hubei
 HN|Hunan
 NM|Inner Mongolia
 JS|Jiangsu
 JX|Jiangxi
 JL|Jilin
 LN|Liaoning
 NX|Ningxia
 QH|Qinghai
 SN|Shaanxi
 SD|Shandong
 SH|Shanghai
 SX|Shanxi
 SC|Sichuan
 TJ|Tianjin
 XZ|Tibet
 XJ|Xinjiang
 YN|Yunnan
 ZJ|Zhejiang
CO|Colombia
CR|Costa Rica
CU|Cuba
CV|Cape Verde
CW|Curaçao
CX|Christmas Island
CY|Cyprus
CZ|Czech Republic
DE|Germany
DJ|Djibouti
DK|Denmark
DM|Dominica
DO|Dominican Republic
DZ|Algeria
EC|Ecuador
EE|Estonia
EG|Egypt
EH|Western Sahara
ER|Eritrea
ES|Spain
ET|Ethiopia
FI|Finland
FJ|Fiji
FK|Falkland Islands (Islas Malvinas)
FM|Micronesia, Federated States of
FO|Faroe Islands
FR|France
GA|Gabon
GB|United Kingdom
GD|Grenada
GE|Georgia
GF|French Guiana
GG|Guernsey
GH|Ghana
GI|Gibraltar
GL|Greenland
GM|Gambia, The
GN|Guinea
GP|Guadeloupe
GQ|Equatorial Guinea
GR|Greece
GS|South Georgia and South Sandwich Islands
GT|Guatemala
GU|Guam
GW|Guinea-Bissau
GY|Guyana
HK|Hong Kong
HM|Heard Island and McDonald Islands
HN|Honduras
HR|Croatia
HT|Haiti
HU|Hungary
ID|Indonesia
IE|Ireland
 CW|Carlow
 CN|Cavan
 CE|Clare
 CO|Cork
 DL|Donegal
 D|Dublin
 G|Galway
 KY|Kerry
 KE|Kildare
 KK|Kilkenny
 LS|Laois
 LM|Leitrim
 LK|Limerick
 LD|Longford
 LH|Louth
 MO|Mayo
 MH|Meath
 MN|Monaghan
 OY|Offaly
 RN|Roscommon
 SO|Sligo
 TA|Tipperary
 WD|Waterford
 WH|Westmeath
 WX|Wexford
 WW|Wicklow
IL|Israel
IM|Isle of Man
IN|India
 AN|Andaman and Nicobar Islands
 AP|Andhra Pradesh
 AR|Arunachal Pradesh
 AS|Assam
 BR|Bihar
 CH|Chandigarh
 CG|Chhattisgarh
 DH|Dadra and Nagar Haveli and Daman and Diu
 DL|Delhi
 GA|Goa
 GJ|Gujarat
 HR|Haryana
 HP|Himachal Pradesh
 JK|Jammu and Kashmir
 JH|Jharkhand
 KA|Karnataka
 KL|Kerala
 LA|Ladakh
 LD|Lakshadweep
 MP|Madhya Pradesh
 MH|Maharashtra
 MN|Manipur
 ML|Meghalaya
 MZ|Mizoram
 NL|Nagaland
 OD|Odisha
 PY|Puducherry
 PB|Punjab
 RJ|Rajasthan
 SK|Sikkim
 TN|Tamil Nadu
 TS|Telangana
 TR|Tripura
 UK|Uttarakhand
 UP|Uttar Pradesh
 WB|West Bengal
IO|British Indian Ocean Territory
IQ|Iraq
IR|Iran
IS|Iceland
IT|Italy
 65|Abruzzo
 77|Basilicata
 78|Calabria
 72|Campania
 45|Emilia-Romagna
 36|Friuli-Venezia Giulia
 62|Lazio
 42|Liguria
 25|Lombardia
 57|Marche
 67|Molise
 21|Piemonte
 75|Puglia
 88|Sardegna
 82|Sicilia
 52|Toscana
 32|Trentino-Alto Adige
 55|Umbria
 23|Valle d'Aosta
 34|Veneto
JE|Jersey
JM|Jamaica
JO|Jordan
JP|Japan
 23|Aichi
 05|Akita
 02|Aomori
 12|Chiba
 38|Ehime
 18|Fukui
 40|Fukuoka
 07|Fukushima
 21|Gifu
 10|Gunma
 34|Hiroshima
 01|Hokkaido
 28|Hyogo
 08|Ibaraki
 17|Ishikawa
 03|Iwate
 37|Kagawa
 46|Kagoshima
 14|Kanagawa
 39|Kochi
 43|Kumamoto
 26|Kyoto
 24|Mie
 04|Miyagi
 45|Miyazaki
 20|Nagano
 42|Nagasaki
 29|Nara
 15|Niigata
 44|Oita
 33|Okayama
 47|Okinawa
 27|Osaka
 41|Saga
 11|Saitama
 25|Shiga
 32|Shimane
 22|Shizuoka
 09|Tochigi
 36|Tokushima
 13|Tokyo
 31|Tottori
 16|Toyama
 30|Wakayama
 06|Yamagata
 35|Yamaguchi
 19|Yamanashi
KE|Kenya
KG|Kyrgyzstan
KH|Cambodia
KI|Kiribati
KM|Comoros
KN|Saint Kitts and Nevis
KP|Korea, Democratic People's Republic of
KR|Korea, Republic of
KW|Kuwait
KY|Cayman Islands
KZ|Kazakhstan
LA|Laos
LB|Lebanon
LC|Saint Lucia
LI|Liechtenstein
LK|Sri Lanka
LR|Liberia
LS|Lesotho
LT|Lithuania
LU|Luxembourg
LV|Latvia
LY|Libya
MA|Morocco
MC|Monaco
MD|Moldova
ME|Montenegro
MF|Saint Martin
MG|Madagascar
MH|Marshall Islands
MK|North Macedonia
ML|Mali
MM|Myanmar
MN|Mongolia
MO|Macao
MP|Northern Mariana Islands
MQ|Martinique
MR|Mauritania
MS|Montserrat
MT|Malta
MU|Mauritius
MV|Maldives
MW|Malawi
MX|Mexico
 AGU|Aguascalientes
 BCN|Baja California
 BCS|Baja California Sur
 CAM|Campeche
 CMX|Ciudad de México
 CHP|Chiapas
 CHH|Chihuahua
 COA|Coahuila de Zaragoza
 COL|Colima
 DUR|Durango
 MEX|Estado de México
 GUA|Guanajuato
 GRO|Guerrero
 HID|Hidalgo
 JAL|Jalisco
 MIC|Michoacán de Ocampo
 MOR|Morelos
 NAY|Nayarit
 NLE|Nuevo León
 OAX|Oaxaca
 PUE|Puebla
 QUE|Querétaro de Arteaga
 ROO|Quintana Roo
 SLP|San Luis Potosí
 SIN|Sinaloa
 SON|Sonora
 TAB|Tabasco
 TAM|Tamaulipas
 TLA|Tlaxcala
 VER|Veracruz
 YUC|Yucatán
 ZAC|Zacatecas
MY|Malaysia
MZ|Mozambique
NA|Namibia
NC|New Caledonia
NE|Niger
NF|Norfolk Island
NG|Nigeria
NI|Nicaragua
NL|Netherlands
NO|Norway
NP|Nepal
NR|Nauru
NU|Niue
NZ|New Zealand
OM|Oman
PA|Panama
PE|Peru
PF|French Polynesia
PG|Papua New Guinea
PH|Philippines
PK|Pakistan
PL|Poland
PM|Saint Pierre and Miquelon
PN|Pitcairn
PR|Puerto Rico
PS|Palestine
PT|Portugal
PW|Palau
PY|Paraguay
QA|Qatar
RE|Réunion
RO|Romania
RS|Serbia
RU|Russia
RW|Rwanda
SA|Saudi Arabia
SB|Solomon Islands
SC|Seychelles
SD|Sudan
SE|Sweden
SG|Singapore
SH|Saint Helena, Ascension and Tristan da Cunha
SI|Slovenia
SK|Slovakia
SL|Sierra Leone
SM|San Marino
SN|Senegal
SO|Somalia
SR|Suriname
SS|South Sudan
ST|Sao Tome and Principe
SV|El Salvador
SX|Sint Maarten (Dutch part)
SY|Syrian Arab Republic
SZ|Eswatini
TC|Turks and Caicos Islands
TD|Chad
TF|French Southern and Antarctic Lands
TG|Togo
TH|Thailand
TJ|Tajikistan
TK|Tokelau
TL|Timor-Leste
TM|Turkmenistan
TN|Tunisia
TO|Tonga
TR|Turkey
TT|Trinidad and Tobago
TV|Tuvalu
TW|Taiwan
TZ|Tanzania
UA|Ukraine
UG|Uganda
UM|United States Minor Outlying Islands
US|United States
 AL|Alabama
 AK|Alaska
 AZ|Arizona
 AR|Arkansas
 CA|California
 CO|Colorado
 CT|Connecticut
 DE|Delaware
 DC|District of Columbia
 FL|Florida
 GA|Georgia
 HI|Hawaii
 ID|Idaho
 IL|Illinois
 IN|Indiana
 IA|Iowa
 KS|Kansas
 KY|Kentucky
 LA|Louisiana
 ME|Maine
 MD|Maryland
 MA|Massachusetts
 MI|Michigan
 MN|Minnesota
 MS|Mississippi
 MO|Missouri
 MT|Montana
 NE|Nebraska
 NV|Nevada
 NH|New Hampshire
 NJ|New Jersey
 NM|New Mexico
 NY|New York
 NC|North Carolina
 ND|North Dakota
 OH|Ohio
 OK|Oklahoma
 OR|Oregon
 PA|Pennsylvania
 RI|Rhode Island
 SC|South Carolina
 SD|South Dakota
 TN|Tennessee
 TX|Texas
 UT|Utah
 VT|Vermont
 VA|Virginia
 WA|Washington
 WV|West Virginia
 WI|Wisconsin
 WY|Wyoming
 AA|Armed Forces Americas
 AE|Armed Forces Europe, Canada, Africa and Middle East
 AP|Armed Forces Pacific
UY|Uruguay
UZ|Uzbekistan
VA|Holy See (Vatican City)
VC|Saint Vincent and the Grenadines
VE|Venezuela, Bolivarian Republic of
VG|Virgin Islands, British
VI|Virgin Islands, U.S.
VN|Vietnam
VU|Vanuatu
WF|Wallis and Futuna
WS|Samoa
XK|Kosovo
YE|Yemen
YT|Mayotte
ZA|South Africa
ZM|Zambia
ZW|Zimbabwe
""";
}

public partial class DescribeFieldResult
{
    private int AddressKind => StateCountryPicklists.Kind(this.field, out _);
}

