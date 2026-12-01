using System;
using System.Collections.Generic;
using IBM.Application;
using IBM.Domain;
using UnityEngine;

namespace IBM.Presentation.UI
{
    internal sealed class CombatPetVisuals : IDisposable
    {
        const float SpritePadding = 4f;
        const float CommonHeight = .42f, RarityStep = .05f;
        const float RearX = .74f, RearGround = .52f;
        const float FrontX = -.34f, FrontTop = .10f;
        const float AttackFollow = .86f, HoverHeight = .057f;
        const float PulseRise = .12f, PulseDuration = .40f;

        sealed class Slot
        {
            public readonly SpriteRenderer Body, Shadow;
            public ulong InstanceId;
            public float PulseAt = float.NegativeInfinity;

            public Slot(Transform parent, Sprite shadow, string name)
            {
                Body = CreateRenderer(parent, name);
                Shadow = CreateRenderer(parent, name + " shadow");
                Shadow.sprite = shadow;
            }

            public void Hide()
            {
                Body.enabled = Shadow.enabled = false;
                InstanceId = 0;
                PulseAt = float.NegativeInfinity;
            }
        }

        readonly Dictionary<ContentId, Sprite> art = new();
        readonly Slot rear, front;
        readonly Texture2D shadowTexture;
        readonly Sprite shadowSprite;

        public CombatPetVisuals(Transform parent)
        {
            const int width = 96, height = 48;
            shadowTexture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "Pet contact shadow",
                filterMode = FilterMode.Bilinear,
                wrapMode = TextureWrapMode.Clamp
            };
            for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float nx = 2f * (x + .5f) / width - 1f;
                float ny = 2f * (y + .5f) / height - 1f;
                float alpha = Mathf.Pow(Mathf.Clamp01(1f - nx * nx - ny * ny), 2.2f);
                shadowTexture.SetPixel(x, y, new Color(.30f, .17f, .08f, alpha));
            }
            shadowTexture.Apply(false, true);
            shadowSprite = Sprite.Create(shadowTexture, new Rect(0, 0, width, height), Vector2.one * .5f, width);
            rear = new Slot(parent, shadowSprite, "Rear combat pet");
            front = new Slot(parent, shadowSprite, "Front combat pet");
        }

        static SpriteRenderer CreateRenderer(Transform parent, string name)
        {
            var renderer = new GameObject(name).AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(parent, false);
            renderer.enabled = false;
            return renderer;
        }

        public void Hide()
        {
            rear.Hide();
            front.Hide();
        }

        public void Pulse(IReadOnlyList<ulong> instances)
        {
            for (int i = 0; i < instances.Count; i++)
            {
                ulong id = instances[i];
                if (rear.InstanceId == id) rear.PulseAt = Time.unscaledTime;
                if (front.InstanceId == id) front.PulseAt = Time.unscaledTime;
            }
        }

        public void Place(CombatPetData rearData, CombatPetData frontData, SpriteRenderer hero, Camera camera,
            Rect safe, Vector2 foot, float heroHeight)
        {
            if (heroHeight <= 0 || camera.pixelHeight <= 0)
            {
                Hide();
                return;
            }
            float unitsPerPixel = 2f * camera.orthographicSize / camera.pixelHeight;
            var heroBody = hero.transform;
            bool falling = Mathf.DeltaAngle(0f, heroBody.localEulerAngles.z) > .01f;
            float advance = falling ? 0f : heroBody.parent.TransformVector(heroBody.localPosition).x / unitsPerPixel;
            float depth = camera.WorldToScreenPoint(heroBody.position).z;
            PlaceSlot(rear, rearData, true, hero, camera, safe, foot, heroHeight, unitsPerPixel, depth, advance);
            PlaceSlot(front, frontData, false, hero, camera, safe, foot, heroHeight, unitsPerPixel, depth, 0f);
        }

        void PlaceSlot(Slot slot, CombatPetData data, bool behind, SpriteRenderer hero, Camera camera,
            Rect safe, Vector2 foot, float heroHeight, float unitsPerPixel, float depth, float advance)
        {
            if (data.InstanceId == 0)
            {
                slot.Hide();
                return;
            }
            if (!art.TryGetValue(data.Species, out var sprite))
            {
                sprite = PetSpeciesArt.Load(data.Species).World;
                art.Add(data.Species, sprite);
            }
            if (sprite == null)
            {
                slot.Hide();
                return;
            }
            if (slot.InstanceId != data.InstanceId)
            {
                slot.InstanceId = data.InstanceId;
                slot.PulseAt = float.NegativeInfinity;
            }

            bool hover = data.Species.Value is "pet_thunder_sprite" or "pet_forest_fairy" or "pet_astral_djinn";
            int tier = Mathf.Clamp((int)data.Rarity - (int)PetRarity.Common, 0, 4);
            float fraction = CommonHeight * (1f + RarityStep * tier);
            float sourceHeight = Mathf.Max(1f, sprite.rect.height - 2f * SpritePadding);
            float baseScale = heroHeight * fraction * unitsPerPixel * sprite.pixelsPerUnit / sourceHeight;
            float age = Time.unscaledTime - slot.PulseAt;
            float pulse = age < PulseRise
                ? Mathf.SmoothStep(0f, .10f, Mathf.Clamp01(age / PulseRise))
                : Mathf.SmoothStep(.10f, 0f, Mathf.Clamp01((age - PulseRise) / (PulseDuration - PulseRise)));
            float scale = baseScale * (1f + pulse);
            float halfWidth = (sprite.rect.width - 2f * SpritePadding) * scale / (2f * sprite.pixelsPerUnit * unitsPerPixel);
            float ground = foot.y + (behind ? RearGround : FrontTop - fraction) * heroHeight;
            float x = foot.x + (behind ? RearX : FrontX) * heroHeight + Mathf.Max(0f, advance) * AttackFollow;
            float margin = safe.width * (9f / 1080f) + halfWidth;
            x = margin * 2f < safe.width ? Mathf.Clamp(x, safe.xMin + margin, safe.xMax - margin) : safe.center.x;

            float phase = Time.unscaledTime * 2.15f + (behind ? 0f : 2.4f);
            float sway = Mathf.Sin(phase);
            float lift = hover ? (HoverHeight + .006f * sway) * heroHeight : 0f;
            var anchor = camera.ScreenToWorldPoint(new Vector3(x, ground + lift, depth));
            var rotation = Quaternion.Euler(0f, 0f, sway * .7f);
            var pivotToFeet = new Vector3(sprite.rect.width * .5f - sprite.pivot.x, SpritePadding - sprite.pivot.y, 0f);
            slot.Body.sprite = sprite;
            slot.Body.transform.SetPositionAndRotation(anchor - rotation * (pivotToFeet * (scale / sprite.pixelsPerUnit)), rotation);
            slot.Body.transform.localScale = Vector3.one * scale;
            slot.Body.sortingLayerID = slot.Shadow.sortingLayerID = hero.sortingLayerID;
            slot.Body.sortingOrder = hero.sortingOrder + (behind ? -1 : 1);
            slot.Body.gameObject.layer = slot.Shadow.gameObject.layer = hero.gameObject.layer;
            slot.Body.enabled = true;

            slot.Shadow.transform.position = camera.ScreenToWorldPoint(new Vector3(x, ground - .003f * heroHeight, depth));
            slot.Shadow.transform.localScale = new Vector3(
                2f * halfWidth * unitsPerPixel * (hover ? .69f : .91f),
                heroHeight * unitsPerPixel * (hover ? .105f : .118f), 1f);
            slot.Shadow.sortingOrder = hero.sortingOrder - 2;
            slot.Shadow.color = new Color(1f, 1f, 1f, hover ? .35f : .49f);
            slot.Shadow.enabled = true;
        }

        public void Dispose()
        {
            UnityEngine.Object.Destroy(rear.Body.gameObject);
            UnityEngine.Object.Destroy(rear.Shadow.gameObject);
            UnityEngine.Object.Destroy(front.Body.gameObject);
            UnityEngine.Object.Destroy(front.Shadow.gameObject);
            UnityEngine.Object.Destroy(shadowSprite);
            UnityEngine.Object.Destroy(shadowTexture);
        }
    }
}
