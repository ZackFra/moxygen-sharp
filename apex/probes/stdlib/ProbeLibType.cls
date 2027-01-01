@IsTest
private class ProbeLibType {
    @IsTest
    static void check() {
        Assert.areEqual('Account', Type.forName('Account').getName(), 'areEqual(\'Account\', Type.forName(\'Account\').getName())');
    }
}
