public class CoveragePostInstallContext implements InstallContext {
    private Version previous;
    private Boolean upgrade;
    private Boolean push;

    public CoveragePostInstallContext(Version previous, Boolean upgrade, Boolean push) {
        this.previous = previous;
        this.upgrade = upgrade;
        this.push = push;
    }

    public Version previousVersion() {
        return previous;
    }

    public Boolean isUpgrade() {
        return upgrade;
    }

    public Boolean isPush() {
        return push;
    }

    public Id installerId() {
        return UserInfo.getUserId();
    }

    public Id organizationId() {
        return UserInfo.getOrganizationId();
    }
}
