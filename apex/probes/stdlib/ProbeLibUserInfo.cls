@IsTest
private class ProbeLibUserInfo {
    @IsTest
    static void check() {
        Assert.isNotNull(UserInfo.getUserId(), 'isNotNull(UserInfo.getUserId())');
        Assert.isTrue(String.valueOf(UserInfo.getOrganizationId()).startsWith('00D'), 'isTrue(String.valueOf(UserInfo.getOrganizationId()).startsWith(\'00D\'))');
        Assert.isNotNull(UserInfo.getUserName(), 'isNotNull(UserInfo.getUserName())');
    }
}
