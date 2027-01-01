public class Trk {
    public static void add(String s) { insert new Contact(FirstName = String.valueOf([SELECT COUNT() FROM Contact]).leftPad(3, '0'), LastName = s); }
    public static List<String> log() { List<String> r = new List<String>(); for (Contact c : [SELECT LastName FROM Contact ORDER BY FirstName]) r.add(c.LastName); return r; }
}
