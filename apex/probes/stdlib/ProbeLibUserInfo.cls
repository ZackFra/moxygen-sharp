@IsTest
private class ProbeLibUserInfo {
    @IsTest
    static void check() {
        Assert.isNotNull(UserInfo.getUserId());
        Assert.isTrue(UserInfo.getOrganizationId().startsWith('00D'));
        Assert.isNotNull(UserInfo.getUserName());
    }
}
