public class CoverageRtHelper {
    public static String typeName() {
        return Trigger.new[0].getSObjectType().getDescribe().getName();
    }
}
