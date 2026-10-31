using UnityEngine;

/// <summary>
/// Three bounded, unscaled reveals. Saving a result again does not replay its award.
/// </summary>
public sealed class BeachStarRatingUI : MonoBehaviour
{
    private readonly BeachStarGraphic[] stars = new BeachStarGraphic[3];
    private BeachAudio soundscape;
    private int earned;
    private int sounded;
    private float elapsed;
    private bool animating;
    private bool paper;

    public static BeachStarRatingUI Create(Transform parent, string name)
    {
        var root = new GameObject(name, typeof(RectTransform), typeof(BeachStarRatingUI));
        root.transform.SetParent(parent, false);
        var view = root.GetComponent<BeachStarRatingUI>();
        view.EnsureStars();
        return view;
    }

    private void EnsureStars()
    {
        for (int i = 0; i < stars.Length; i++)
        {
            if (stars[i] != null) continue;
            var child = new GameObject("Star" + (i + 1), typeof(RectTransform), typeof(CanvasRenderer), typeof(BeachStarGraphic));
            child.transform.SetParent(transform, false);
            stars[i] = child.GetComponent<BeachStarGraphic>();
            stars[i].raycastTarget = false;
            BeachUILayout.Region((RectTransform)child.transform, new Vector2(i / 3f + 0.025f, 0f), new Vector2((i + 1) / 3f - 0.025f, 1f));
        }
    }

    public void Present(int count, bool animate, BeachAudio audio = null, bool onPaper = false)
    {
        EnsureStars();
        earned = Mathf.Clamp(count, 0, 3);
        paper = onPaper;
        soundscape = audio;
        elapsed = 0f;
        sounded = 0;
        animating = animate && Application.isPlaying;
        Sample(animating ? 0f : 2f, false);
    }

    private void Update()
    {
        if (!animating) return;
        elapsed += Time.unscaledDeltaTime;
        Sample(elapsed, true);
        if (elapsed >= 1.6f) animating = false;
    }

    private void Sample(float seconds, bool playSound)
    {
        for (int i = 0; i < stars.Length; i++)
        {
            float age = seconds - (0.1f + i * 0.4f);
            bool dropping = i < earned && age >= 0f;
            float contactAge = age - 0.24f;
            bool landed = dropping && contactAge >= 0f;
            stars[i].SetState(dropping, paper);
            float y = 0f;
            Vector3 scale = Vector3.one;
            float rotation = 0f;
            float alpha = 1f;
            if (dropping && !landed)
            {
                float fall = Mathf.Clamp01(age / 0.24f);
                float acceleration = fall * fall * fall;
                y = 75f * (1f - acceleration);
                scale = Vector3.one * Mathf.Lerp(1.55f, 1f, acceleration);
                rotation = Mathf.Lerp(i % 2 == 0 ? -15f : 15f, 0f, fall);
                alpha = Mathf.Clamp01(fall * 5f);
            }
            else if (landed && contactAge < 0.22f)
            {
                // A short compression on contact, followed by one small rebound.
                float squash = contactAge < 0.055f ? 1f - contactAge / 0.055f : 0f;
                float bounce = contactAge >= 0.055f ? Mathf.Sin((contactAge - 0.055f) / 0.165f * Mathf.PI) : 0f;
                scale = new Vector3(1f + squash * 0.16f, 1f - squash * 0.16f, 1f);
                y = bounce * 8f;
            }

            ((RectTransform)stars[i].transform).anchoredPosition = Vector2.up * y;
            stars[i].transform.localScale = scale;
            stars[i].transform.localRotation = Quaternion.Euler(0f, 0f, rotation);
            stars[i].color = new Color(1f, 1f, 1f, alpha);
            if (playSound && landed && sounded <= i)
            {
                sounded = i + 1;
                if (soundscape != null) soundscape.Play((BeachAudioCue)((int)BeachAudioCue.Star1 + i));
            }
        }
    }

    private void OnDisable()
    {
        animating = false;
        if (stars[0] != null) Sample(2f, false);
    }
}
