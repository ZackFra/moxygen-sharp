public class CoveragePostInstall implements InstallHandler {
    public void onInstall(InstallContext context) {
        String label = 'Installed';
        if (context.isUpgrade()) {
            label = 'Upgraded';
            Version previous = context.previousVersion();
            if (previous != null) {
                label = label + ' ' + previous.major() + '.' + previous.minor();
            }
        }
        if (context.isPush()) {
            label = label + ' Push';
        }
        insert new Account(Name = label);
    }
}
