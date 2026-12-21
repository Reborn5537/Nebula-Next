namespace Nebula.Map;

//視界外のドアの開閉を見えなくする。影の中には常に閉じたドアを表示する。
internal static class SilentDoors
{
    public static void SetUp(ShipStatus ship)
    {
        var sampler = UnityHelper.CreateObject<SpriteRenderer>("DoorSpriteSampler", null, UnityEngine.Vector3.zero);
        sampler.gameObject.AddComponent<Animator>();

        foreach (var door in ship.AllDoors)
        {
            var plain = door.TryCast<PlainDoor>();
            if (plain != null)
            {
                AddShadowCopy(plain.animator.GetComponent<SpriteRenderer>(), SampleLastFrame(sampler, plain.CloseDoorAnim));
                continue;
            }

            var mushroomDoor = door.TryCast<MushroomWallDoor>();
            if (mushroomDoor != null)
            {
                foreach (var mushroom in mushroomDoor.mushrooms) AddShadowCopy(mushroom.sprite, SampleLastFrame(sampler, mushroom.showClip));
            }
        }

        GameObject.Destroy(sampler.gameObject);
    }

    private static Sprite SampleLastFrame(SpriteRenderer sampler, AnimationClip clip)
    {
        clip.SampleAnimation(sampler.gameObject, clip.length - 0.5f / clip.frameRate);
        return sampler.sprite;
    }

    private static void AddShadowCopy(SpriteRenderer original, Sprite closedSprite)
    {
        var shadow = UnityHelper.CreateObject<SpriteRenderer>("ShadowDoor", original.transform, UnityEngine.Vector3.zero, LayerExpansion.GetShadowLayer());
        shadow.sprite = closedSprite;
        shadow.flipX = original.flipX;
        shadow.flipY = original.flipY;

        original.gameObject.layer = LayerExpansion.GetDefaultLayer();
    }
}
