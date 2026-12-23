mergeInto(LibraryManager.library, {
  Y8_ShowRewardedAd: function (adNamePtr, gameObjectNamePtr) {
    var adName = UTF8ToString(adNamePtr);
    var goName = UTF8ToString(gameObjectNamePtr);

    function send(method, arg) {
      if (window.unityInstance) {
        window.unityInstance.SendMessage(goName, method, arg || "");
      }
    }

    if (!window.y8Sdk) {
      console.log("Y8 SDK not yet initialized");
      send("OnY8RewardDismissed", "not_ready");
      return;
    }

    var settled = false;
    window.y8Sdk.showAd({
      type: "reward",
      name: adName,
      beforeAd: function () {
        send("OnY8BeforeAd", "");
      },
      afterAd: function () {
        send("OnY8AfterAd", "");
      },
      beforeReward: function (showAdFn) {
        showAdFn();
      },
      adDismissed: function () {
        console.log("Ad skipped, no reward");
        if (!settled) {
          settled = true;
          send("OnY8RewardDismissed", "dismissed");
        }
      },
      adViewed: function () {
        if (!settled) {
          settled = true;
          send("OnY8RewardViewed", "");
        }
      },
      adBreakDone: function (info) {
        var status = info && info.breakStatus ? info.breakStatus : "done";
        console.log("Ad break done:", status);
        if (!settled) {
          settled = true;
          send("OnY8RewardDismissed", status);
        }
      }
    }).catch(function (e) {
      console.error(e);
      if (!settled) {
        settled = true;
        send("OnY8RewardDismissed", "error");
      }
    });
  },

  Y8_ShowMidgameAd: function (adTypePtr, adNamePtr, gameObjectNamePtr) {
    var adType = UTF8ToString(adTypePtr);
    var adName = UTF8ToString(adNamePtr);
    var goName = UTF8ToString(gameObjectNamePtr);

    function send(method, arg) {
      if (window.unityInstance) {
        window.unityInstance.SendMessage(goName, method, arg || "");
      }
    }

    if (!window.y8Sdk) {
      console.log("Y8 SDK not yet initialized");
      send("OnY8MidgameDone", "not_ready");
      return;
    }

    var settled = false;
    window.y8Sdk.showAd({
      type: adType || "next",
      name: adName || "level-complete",
      beforeAd: function () {
        send("OnY8BeforeAd", "");
      },
      afterAd: function () {
        send("OnY8AfterAd", "");
      },
      adBreakDone: function (info) {
        var status = info && info.breakStatus ? info.breakStatus : "done";
        console.log("Ad break done:", status);
        if (!settled) {
          settled = true;
          send("OnY8MidgameDone", status);
        }
      }
    }).catch(function (e) {
      console.error(e);
      if (!settled) {
        settled = true;
        send("OnY8MidgameDone", "error");
      }
    });
  }
});
