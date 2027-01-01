@IsTest
private class CoveragePostInstallTest {
    @IsTest
    static void installHandlerRunsDirectly() {
        CoveragePostInstall handler = new CoveragePostInstall();
        CoveragePostInstallContext fresh = new CoveragePostInstallContext(null, false, false);
        handler.onInstall(fresh);
        Assert.areEqual(1, [SELECT Id FROM Account WHERE Name = 'Installed Triggered'].size(), 'fresh install');
        Assert.areEqual(UserInfo.getUserId(), fresh.installerId(), 'installer');
        Assert.areEqual(UserInfo.getOrganizationId(), fresh.organizationId(), 'org');
        Assert.isNull(fresh.previousVersion(), 'no previous version');
        Assert.isFalse(fresh.isUpgrade(), 'fresh is not upgrade');
        Assert.isFalse(fresh.isPush(), 'fresh is not push');

        CoveragePostInstallContext upgrade = new CoveragePostInstallContext(new Version(1, 0), true, true);
        handler.onInstall(upgrade);
        Assert.areEqual(1, [SELECT Id FROM Account WHERE Name = 'Upgraded 1.0 Push Triggered'].size(), 'upgrade push');
        Assert.areEqual(0, upgrade.previousVersion().compareTo(new Version(1, 0)), 'previous version');
        Assert.isTrue(upgrade.isUpgrade(), 'upgrade flag');
        Assert.isTrue(upgrade.isPush(), 'push flag');
    }

    @IsTest
    static void testInstallInvokesHandler() {
        Test.testInstall(new CoveragePostInstall(), null);
        Assert.areEqual(1, [SELECT Id FROM Account WHERE Name = 'Installed Triggered'].size(), 'testInstall fresh');
        Test.testInstall(new CoveragePostInstall(), new Version(1, 2), true);
        Assert.areEqual(1, [SELECT Id FROM Account WHERE Name = 'Upgraded 1.2 Push Triggered'].size(), 'testInstall upgrade');
    }
}
