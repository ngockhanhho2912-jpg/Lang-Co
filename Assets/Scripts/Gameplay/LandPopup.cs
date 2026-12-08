using System;
using LangCo.Shop;
using UnityEngine;
using UnityEngine.UI;

namespace LangCo.Gameplay
{
    /// <summary>Popup "Mở rộng" (mua lô đất): ảnh lô đất, "Mua lô đất này?", nút nén vàng + nút tiền đồng.</summary>
    public class LandPopup : MonoBehaviour
    {
        public PopupAnim anim;
        public Button closeButton;
        public Text question;
        public Button goldButton, coinButton;
        public Text goldPriceText, coinPriceText;

        /// <summary>true = trả bằng nén vàng.</summary>
        public event Action<bool> BuyPressed;

        public bool IsOpen => anim != null && anim.IsOpen;

        bool wired;
        float goldX, coinX, centerX;
        string questionDefault;
        float flashUntil;

        void Wire()
        {
            if (wired) return;
            wired = true;
            goldX = ((RectTransform)goldButton.transform).anchoredPosition.x;
            coinX = ((RectTransform)coinButton.transform).anchoredPosition.x;
            centerX = (goldX + coinX) * 0.5f;
            questionDefault = question.text;
            closeButton.onClick.AddListener(Close);
            goldButton.onClick.AddListener(() => BuyPressed?.Invoke(true));
            coinButton.onClick.AddListener(() => BuyPressed?.Invoke(false));
        }

        /// <summary>goldPrice 0 = Excel chưa có giá vàng -> chỉ hiện nút tiền đồng (căn giữa).</summary>
        public void Show(long coinPrice, int goldPrice)
        {
            Wire();
            question.text = questionDefault;
            flashUntil = 0f;
            coinPriceText.text = ShopFormat.Number(coinPrice);
            goldPriceText.text = ShopFormat.Number(goldPrice);
            bool showGold = goldPrice > 0, showCoin = coinPrice > 0;
            Place(goldButton, showGold, showCoin ? goldX : centerX);
            Place(coinButton, showCoin, showGold ? coinX : centerX);
            anim.Show();
        }

        static void Place(Button b, bool show, float x)
        {
            b.gameObject.SetActive(show);
            var rt = (RectTransform)b.transform;
            rt.anchoredPosition = new Vector2(x, rt.anchoredPosition.y);
        }

        /// <summary>Báo lỗi tạm thay câu hỏi (vd. "Không đủ xu").</summary>
        public void Flash(string text)
        {
            question.text = text;
            flashUntil = Time.unscaledTime + 2f;
        }

        void Update()
        {
            if (flashUntil > 0f && Time.unscaledTime > flashUntil) { flashUntil = 0f; question.text = questionDefault; }
        }

        public void Close() { if (anim != null && anim.IsOpen) anim.Hide(); }
    }
}
