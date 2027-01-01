public class Hnd { public static void run(List<SObject> rows) { for (SObject a : rows) a.put('Description', 'gen'); } }
