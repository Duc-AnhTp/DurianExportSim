using System.Collections;
using System.Reflection;
using Game.Core;
using Game.UI;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace Game.Tests.PlayMode
{
    public class GoldenSeasonPlayModeTests
    {
        GameObject _root;
        GoldenSeasonView _view;

        [UnitySetUp]
        public IEnumerator SetUp()
        {
            Localization.Current = Lang.VI;
            Localization.Reload();
            _root = new GameObject("GameRoot_Test");
            _view = _root.AddComponent<GoldenSeasonView>();
            yield return null; // cho phép Start() chạy
        }

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            if (_root != null) Object.Destroy(_root);
            foreach (var es in Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                Object.Destroy(es.gameObject);
            yield return null;
        }

        T GetField<T>(string name) where T : class =>
            typeof(GoldenSeasonView).GetField(name, BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(_view) as T;

        void Invoke(string name) =>
            typeof(GoldenSeasonView).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance)?.Invoke(_view, null);

        [UnityTest]
        public IEnumerator EventSystem_SingleInstanceWithInputModule()
        {
            var all = Object.FindObjectsByType<EventSystem>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            Assert.AreEqual(1, all.Length);
            Assert.NotNull(all[0].GetComponent<BaseInputModule>());
            yield return null;
        }

        [UnityTest]
        public IEnumerator TopLangBar_HeightAtLeast44_AndNoDuplicateStartLangs()
        {
            var bar = GetField<GameObject>("_langBarGlobal");
            Assert.NotNull(bar);
            var rt = bar.GetComponent<RectTransform>();
            Assert.GreaterOrEqual(rt.rect.height, 44f, "TopLangBar phải cao >= 44px");
            Assert.IsNull(GameObject.Find("StartLangs"), "Không được còn thanh StartLangs trùng lặp");
            yield return null;
        }

        [UnityTest]
        public IEnumerator InvestCard_WcagContrastAA_SelectedAndReady()
        {
            Assert.GreaterOrEqual(UITheme.ContrastRatio(UITheme.TextDark, UITheme.Gold), 4.5f);
            Assert.GreaterOrEqual(UITheme.ContrastRatio(UITheme.TextPrimary, UITheme.EmeraldDark), 4.5f);
            Assert.GreaterOrEqual(UITheme.ContrastRatio(UITheme.Cyan, UITheme.CardElevated), 4.5f);
            Assert.GreaterOrEqual(UITheme.ContrastRatio(UITheme.TextMuted, UITheme.BgDeep), 4.5f);

            GetField<InputField>("_idInput").text = "001";
            GetField<InputField>("_seedInput").text = "23";
            Invoke("OnStartGame");
            yield return null;

            var btnCold = GetField<Button>("_btnCold");
            var titleCold = GetField<Text>("_txtCold");
            var statusCold = GetField<Text>("_txtColdStatus");
            btnCold.onClick.Invoke();
            yield return null;

            var bg = btnCold.GetComponent<Image>().color;
            Assert.GreaterOrEqual(UITheme.ContrastRatio(titleCold.color, bg), 4.5f, "Tên nút đầu tư khi chọn phải đạt WCAG AA");
            Assert.GreaterOrEqual(UITheme.ContrastRatio(statusCold.color, bg), 4.5f, "Trạng thái nút đầu tư khi chọn phải đạt WCAG AA");
        }

        [UnityTest]
        public IEnumerator EndModal_ReTranslatesOnLanguageSwitch()
        {
            GetField<InputField>("_idInput").text = "FXB2";
            GetField<InputField>("_seedInput").text = "1";
            Invoke("OnStartGame");
            yield return null;

            var d = new Decision { Containers = 5, LinkedShare = 1f, RoadShare = 1f, Testing = TestTiming.AfterPacking, Payment = Payment.Upfront, BuyColdStorage = true, ExpandPlant = true };
            typeof(GoldenSeasonView).GetField("_d", BindingFlags.NonPublic | BindingFlags.Instance).SetValue(_view, d);
            Invoke("OnCloseMonth");
            yield return null;

            Assert.IsTrue(GetField<GameObject>("_endModal").activeSelf);
            var endStats = GetField<Text>("_endStats").text;
            Assert.IsTrue(endStats.Contains(Balance.RulesetVersion));
            Assert.IsTrue(endStats.Contains(Balance.RulesetHash));

            var titleVi = GetField<Text>("_endTitle").text;
            Localization.Current = Lang.EN;
            Invoke("RefreshLocalization");
            var titleEn = GetField<Text>("_endTitle").text;
            Localization.Current = Lang.ZH;
            Invoke("RefreshLocalization");
            var titleZh = GetField<Text>("_endTitle").text;

            Assert.AreNotEqual(titleVi, titleEn);
            Assert.AreNotEqual(titleEn, titleZh);
            Assert.AreEqual(Localization.T("copy_code"), GetField<Text>("_endCopyBtnTxt").text);
        }

        [UnityTest]
        public IEnumerator StartError_ReTranslatesOnLanguageSwitch()
        {
            GetField<InputField>("_idInput").text = "";
            Invoke("OnStartGame");
            var errVi = GetField<Text>("_startErrorText").text;
            Assert.IsNotEmpty(errVi);

            Localization.Current = Lang.EN;
            Invoke("RefreshLocalization");
            var errEn = GetField<Text>("_startErrorText").text;
            Assert.AreNotEqual(errVi, errEn);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ForecastOnly_DoesNotRebuildSparkline()
        {
            GetField<InputField>("_idInput").text = "SV1";
            GetField<InputField>("_seedInput").text = "23";
            Invoke("OnStartGame");
            yield return null;

            var chart = GetField<SparklineChart>("_chart");
            int before = chart.RebuildVersion;
            Invoke("RefreshForecastOnly");
            Assert.AreEqual(before, chart.RebuildVersion);
        }
    }
}
