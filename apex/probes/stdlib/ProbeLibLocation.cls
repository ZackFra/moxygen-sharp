@IsTest
private class ProbeLibLocation {
    @IsTest
    static void check() {
        Location a = Location.newInstance(0, 0);
        Assert.areEqual(0.0, Location.getDistance(a, Location.newInstance(0, 0), 'km'), 'areEqual(0.0, Location.getDistance(a, Location.newInstance(0, 0), \'km\'))');
    }
}
