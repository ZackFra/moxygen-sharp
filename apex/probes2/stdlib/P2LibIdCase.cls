@IsTest
private class P2LibIdCase {
    @IsTest
    static void check() {
        Id i = UserInfo.getUserId();
        Map<Id, Integer> m = new Map<Id, Integer>{i => 1};
        Assert.isTrue(m.containsKey(String.valueOf(i).left(15)), 'm.containsKey(String.valueOf(i).left(15))');
    }
}
