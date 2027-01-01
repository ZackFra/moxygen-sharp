trigger P2TrgBeforeUpdateVisibleT0 on Account (before update) {
    Trigger.new[0].Description = 'changed';
}
