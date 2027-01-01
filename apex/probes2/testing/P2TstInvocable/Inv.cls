public class Inv { @InvocableMethod(label='Run' description='d') public static List<String> run(List<String> l) { return new List<String>{l[0].toUpperCase()}; } }
