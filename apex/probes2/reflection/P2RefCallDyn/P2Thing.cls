public class P2Thing implements Callable {
    public Object call(String action, Map<String, Object> args) {
        switch on action { when 'add' { return (Integer) args.get('a') + (Integer) args.get('b'); } when else { return null; } }
    }
}
