public class Trk {
    public static Integer calls = 0;
    public static List<Integer> sizes = new List<Integer>();
    public static List<String> log = new List<String>();
    public static Boolean flag = false;
    public static String text;
    public static void rec() { calls++; sizes.add(Trigger.size); log.add(String.valueOf(Trigger.operationType)); }
}
