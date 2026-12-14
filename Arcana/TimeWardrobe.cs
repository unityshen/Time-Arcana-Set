using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using LegendAPI;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace ChaosFlame
{
    internal static class TimeBook
    {
        internal const string ElementName = "时间";
        internal static ElementType Element { get; private set; }
        internal static bool Registered { get; private set; }

        private static readonly Dictionary<string, Sprite> RecoloredCache = new Dictionary<string, Sprite>();
        private static readonly Type SbObjRefType = typeof(SpellBookUI).GetNestedType("SpellBookObjRef", BindingFlags.NonPublic);
        private static readonly FieldInfo SbRefField = AccessTools.Field(typeof(SpellBookUI), "sbRef");
        private static readonly FieldInfo SbInfoPageField = SbObjRefType != null ? AccessTools.Field(SbObjRefType, "infoPage") : null;
        private static readonly FieldInfo SbElementPageField = SbObjRefType != null ? AccessTools.Field(SbObjRefType, "elementPage") : null;
        private static readonly FieldInfo SbEleOverlayField = SbObjRefType != null ? AccessTools.Field(SbObjRefType, "elementPageOverlay") : null;
        private static readonly FieldInfo SbElePageDictField = SbObjRefType != null ? AccessTools.Field(SbObjRefType, "elePageDict") : null;
        private static readonly FieldInfo SbInkObjField = SbObjRefType != null ? AccessTools.Field(SbObjRefType, "inkElementsObj") : null;
        private static readonly FieldInfo SbInkDictField = SbObjRefType != null ? AccessTools.Field(SbObjRefType, "eleInkIconDict") : null;
        private static readonly FieldInfo SbMoreRightField = SbObjRefType != null ? AccessTools.Field(SbObjRefType, "moreRightGuide") : null;
        private static readonly FieldInfo SbEleSpellDictField = AccessTools.Field(typeof(SpellBookUI), "eleSpellDict");
        private static readonly FieldInfo SbCurPageIdxField = AccessTools.Field(typeof(SpellBookUI), "currentSpellPageIndex");
        private static readonly MethodInfo PreHandleSelMethod = AccessTools.Method(typeof(SBPlayerUI), "PreHandleSelection");
        private static readonly MethodInfo PostHandleSelMethod = AccessTools.Method(typeof(SBPlayerUI), "PostHandleSelection");

        internal static bool IsTimeSkill(string id) => id == ChaosFlamePlugin.BasicId || id == TimeIds.Anchor ||
            id == TimeIds.Borrow || id == TimeIds.Sand || id == TimeIds.Replay || id == TimeIds.Dial ||
            id == TimeIds.Foresight || id == TimeIds.D4C || ChaosFlamePlugin.IsSpaceSkill(id);

        internal static void Register()
        {
            Sprite emblem = TimeArt.Sprite("time_emblem");
            Element = Elements.Register(new ElementInfo
            {
                name = ElementName,
                color = new Color(0.62f, 0.38f, 0.96f, 1f),
                icon = emblem,
                iconInk = emblem
            });
            Registered = true;
            EnsureNewSpellManagerEntry();

            foreach (SpellBookUI book in Resources.FindObjectsOfTypeAll<SpellBookUI>())
            {
                if (book != null && book.gameObject.scene.IsValid())
                    EnsureSpellBookBookmark(book);
            }
        }

        internal static void EnsureNewSpellManagerEntry()
        {
            if (!Registered || Player.NewSpellManager == null || Player.NewSpellManager.elementUnlockCount == null)
                return;
            if (!Player.NewSpellManager.elementUnlockCount.ContainsKey(Element))
                Player.NewSpellManager.elementUnlockCount[Element] = 0;
        }

        internal static void EnsureSpellBookBookmark(SpellBookUI book)
        {
            if (!Registered || book == null || SbRefField == null)
                return;
            EnsureNewSpellManagerEntry();

            object sbRef = SbRefField.GetValue(book);
            if (sbRef == null)
                return;

            Sprite emblem = TimeArt.Sprite("time_emblem");

            // 1. Colored Page Frame Overlay (elePageDict) & Opaque Ink Crest (eleInkIconDict)
            var elePageDict = SbElePageDictField?.GetValue(sbRef) as Dictionary<ElementType, GameObject>;
            var overlayRoot = SbEleOverlayField?.GetValue(sbRef) as GameObject;
            if (elePageDict != null && overlayRoot != null && !elePageDict.ContainsKey(Element)
                && elePageDict.TryGetValue(ElementType.Water, out GameObject waterOverlay) && waterOverlay != null)
            {
                GameObject timeOverlay = Object.Instantiate(waterOverlay, overlayRoot.transform);
                timeOverlay.name = "Time";
                RecolorHierarchyImages(timeOverlay, selectedTone: false, addClockStamp: false);
                timeOverlay.SetActive(false);
                elePageDict[Element] = timeOverlay;
            }

            var inkDict = SbInkDictField?.GetValue(sbRef) as Dictionary<ElementType, GameObject>;
            var inkRoot = SbInkObjField?.GetValue(sbRef) as GameObject;
            if (inkDict != null && inkRoot != null)
            {
                if (!inkDict.TryGetValue(Element, out GameObject inkObj) || inkObj == null)
                {
                    if (inkDict.TryGetValue(ElementType.Water, out GameObject waterInk) && waterInk != null)
                    {
                        inkObj = Object.Instantiate(waterInk, inkRoot.transform);
                        inkObj.name = "Time";
                        inkObj.SetActive(false);
                        inkDict[Element] = inkObj;
                    }
                }
                if (inkObj != null)
                {
                    var img = inkObj.GetComponent<Image>();
                    if (img != null)
                    {
                        img.sprite = emblem;
                        img.color = Color.white;
                    }
                }
            }

            // 2. Side Bookmark Tabs on CardInfoPage (eleTabDict, eleTabSelDict, eleNewTabDict, miniEleIconDict)
            var infoPage = SbInfoPageField?.GetValue(sbRef) as SBCardInfoPageUI;
            if (infoPage != null)
                SetupCardInfoBookmarks(infoPage, emblem);

            // 3. Element Directory Row on ElementPage (SBElementPageUI)
            var elementPage = SbElementPageField?.GetValue(sbRef) as SBElementPageUI;
            if (elementPage != null)
                SetupElementDirectoryEntry(elementPage, emblem);
        }

        private static void SetupCardInfoBookmarks(SBCardInfoPageUI infoPage, Sprite emblem)
        {
            if (infoPage.eleTabDict != null && !infoPage.eleTabDict.ContainsKey(Element)
                && infoPage.eleTabDict.TryGetValue(ElementType.Water, out GameObject waterTab) && waterTab != null
                && infoPage.eleTabSelDict != null && infoPage.eleTabSelDict.TryGetValue(ElementType.Water, out GameObject waterSelTab) && waterSelTab != null
                && infoPage.eleNewTabDict != null && infoPage.eleNewTabDict.TryGetValue(ElementType.Water, out Image waterNewImg) && waterNewImg != null)
            {
                GameObject timeTab = Object.Instantiate(waterTab, infoPage.eleTabs);
                timeTab.name = "Time";
                RecolorHierarchyImages(timeTab, selectedTone: false, addClockStamp: true);
                AttachOrReplaceBookmarkIcon(timeTab.transform, emblem, selected: false);
                infoPage.eleTabDict[Element] = timeTab;

                GameObject timeSelTab = Object.Instantiate(waterSelTab, infoPage.eleSelTabs);
                timeSelTab.name = "Time";
                RecolorHierarchyImages(timeSelTab, selectedTone: true, addClockStamp: true);
                AttachOrReplaceBookmarkIcon(timeSelTab.transform, emblem, selected: true);
                timeSelTab.SetActive(false);
                infoPage.eleTabSelDict[Element] = timeSelTab;

                GameObject timeNewObj = Object.Instantiate(waterNewImg.gameObject, infoPage.eleNewTabMarkers);
                timeNewObj.name = "Time";
                Image timeNewImg = timeNewObj.GetComponent<Image>();
                if (timeNewImg != null) timeNewImg.enabled = false;
                infoPage.eleNewTabDict[Element] = timeNewImg;

                ArrangeBookmarks(infoPage);
            }

            if (infoPage.miniEleIconDict != null && infoPage.miniElementIcons != null)
            {
                if (!infoPage.miniEleIconDict.TryGetValue(Element, out GameObject miniObj) || miniObj == null)
                {
                    if (infoPage.miniEleIconDict.TryGetValue(ElementType.Water, out GameObject waterMini) && waterMini != null)
                    {
                        miniObj = Object.Instantiate(waterMini, infoPage.miniElementIcons);
                        miniObj.name = "Time";
                        miniObj.SetActive(false);
                        infoPage.miniEleIconDict[Element] = miniObj;
                    }
                }
                if (miniObj != null)
                {
                    var img = miniObj.GetComponent<Image>();
                    if (img != null)
                    {
                        img.sprite = emblem;
                        img.color = Color.white;
                    }
                }
            }
        }

        // Keep the six vanilla entries in the order used by the book. Include other
        // registered elements before Time, in the same order in both navigation views.
        private static ElementType[] ElementOrder(Dictionary<ElementType,GameObject> icons)
        {
            var list=new List<ElementType>();
            foreach(var el in new[]{ElementType.Fire,ElementType.Air,ElementType.Earth,ElementType.Lightning,ElementType.Water,ElementType.Chaos})
                if(icons.ContainsKey(el))list.Add(el);
            var more=new List<ElementType>();
            foreach(var el in icons.Keys)if(el!=Element && !list.Contains(el) && icons[el]!=null)more.Add(el);
            more.Sort();list.AddRange(more);
            if(icons.ContainsKey(Element))list.Add(Element);
            return list.ToArray();
        }

        private static void ArrangeBookmarks(SBCardInfoPageUI infoPage)
        {
            var order=ElementOrder(infoPage.eleTabDict);
            if (!infoPage.eleTabDict.TryGetValue(ElementType.Fire, out GameObject fireTab)
                || !infoPage.eleTabDict.TryGetValue(ElementType.Chaos, out GameObject chaosTab)
                || fireTab == null || chaosTab == null)
                return;

            Vector3 startPos = fireTab.transform.localPosition;
            Vector3 origSpan = chaosTab.transform.localPosition - startPos;
            if(order.Length>7)foreach(var obj in infoPage.eleTabDict.Values){
                if(obj!=null && (obj.transform.localPosition-startPos).sqrMagnitude>origSpan.sqrMagnitude)
                    origSpan=obj.transform.localPosition-startPos;
            }
            Vector3 newStep=origSpan*(order.Length>7?1f:1.12f)/Mathf.Max(1,order.Length-1);
            for (int i = 0; i < order.Length; i++)
            {
                ElementType el = order[i];
                if (!infoPage.eleTabDict.TryGetValue(el, out GameObject tab) || tab == null)
                    continue;
                Vector3 oldPos = tab.transform.localPosition;
                Vector3 targetPos = startPos + newStep * i;
                Vector3 delta = targetPos - oldPos;
                tab.transform.localPosition = targetPos;

                if (infoPage.eleTabSelDict.TryGetValue(el, out GameObject sel) && sel != null)
                {
                    if (el == Element && infoPage.eleTabSelDict.TryGetValue(ElementType.Water, out GameObject waterSel) && waterSel != null)
                        sel.transform.localPosition = new Vector3(waterSel.transform.localPosition.x, targetPos.y, waterSel.transform.localPosition.z);
                    else
                        sel.transform.localPosition += new Vector3(0f, delta.y, 0f);
                }
                if (infoPage.eleNewTabDict.TryGetValue(el, out Image newImg) && newImg != null)
                {
                    if (el == Element && infoPage.eleNewTabDict.TryGetValue(ElementType.Water, out Image waterNew) && waterNew != null)
                        newImg.transform.localPosition = new Vector3(waterNew.transform.localPosition.x, targetPos.y, waterNew.transform.localPosition.z);
                    else
                        newImg.transform.localPosition += new Vector3(0f, delta.y, 0f);
                }
            }
        }

        private static void AttachOrReplaceBookmarkIcon(Transform tabTrans, Sprite emblem, bool selected)
        {
            if (tabTrans == null || emblem == null) return;
            Image rootImg = tabTrans.GetComponent<Image>();
            foreach (Image childImg in tabTrans.GetComponentsInChildren<Image>(true))
            {
                if (childImg != null && childImg != rootImg)
                {
                    childImg.sprite = emblem;
                    childImg.color = Color.white;
                    return;
                }
            }
            var iconGo = new GameObject("TimeTabCrest");
            var rt = iconGo.AddComponent<RectTransform>();
            rt.SetParent(tabTrans, false);
            RectTransform parentRt = tabTrans as RectTransform;
            float side = parentRt != null ? Mathf.Clamp(Mathf.Min(parentRt.rect.width, parentRt.rect.height) * 0.64f, 14f, 28f) : 18f;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = new Vector2(selected ? -2f : 0f, 0f);
            rt.sizeDelta = new Vector2(side, side);
            var badge = iconGo.AddComponent<Image>();
            badge.sprite = emblem;
            badge.color = Color.white;
            badge.raycastTarget = false;
        }

        private static void SetupElementDirectoryEntry(SBElementPageUI elementPage, Sprite emblem)
        {
            if (elementPage.eleTrans == null || elementPage.eleIconDict == null || elementPage.eleIconDict.ContainsKey(Element))
                return;
            Transform waterRow = elementPage.eleTrans.Find("Water");
            Transform fireRow = elementPage.eleTrans.Find("Fire");
            Transform chaosRow = elementPage.eleTrans.Find("Chaos");
            if (waterRow == null || fireRow == null || chaosRow == null)
                return;

            GameObject timeRow = Object.Instantiate(waterRow.gameObject, elementPage.eleTrans);
            timeRow.name = "Time";

            GameObject iconObj = timeRow.transform.Find("ElementIcon")?.gameObject;
            GameObject selIconObj = timeRow.transform.Find("ElementSelIcon")?.gameObject;
            Text nameTxt = timeRow.transform.Find("ElementText")?.GetComponent<Text>();
            Text countTxt = timeRow.transform.Find("ElementCounter")?.GetComponent<Text>();
            Image newImg = timeRow.transform.Find("NewMarker")?.GetComponent<Image>();
            if (iconObj == null || selIconObj == null || nameTxt == null || countTxt == null || newImg == null)
            {
                Object.Destroy(timeRow);
                return;
            }

            Image iconImg = iconObj.GetComponent<Image>();
            if (iconImg != null) { iconImg.sprite = emblem; iconImg.color = Color.white; }
            Image selImg = selIconObj.GetComponent<Image>();
            if (selImg != null) { selImg.sprite = emblem; selImg.color = new Color(1f, 0.94f, 0.72f, 1f); }
            selIconObj.SetActive(false);
            newImg.enabled = false;
            nameTxt.text = TextManager.currentLanguage == ChaosLang.Chinese ? ElementName : "Time";

            elementPage.eleIconDict[Element] = iconObj;
            elementPage.eleIconSelDict[Element] = selIconObj;
            elementPage.eleTextDict[Element] = nameTxt;
            elementPage.eleCounterDict[Element] = countTxt;
            elementPage.eleNewDict[Element] = newImg;

            var rows=ElementOrder(elementPage.eleIconDict);
            Vector3 first=fireRow.localPosition;
            Vector3 span=chaosRow.localPosition-first;
            if(rows.Length>7)foreach(var obj in elementPage.eleIconDict.Values){
                var tr=obj==null?null:obj.transform.parent;
                if(tr!=null && tr.parent==elementPage.eleTrans && (tr.localPosition-first).sqrMagnitude>span.sqrMagnitude)
                    span=tr.localPosition-first;
            }
            Vector3 step=span*(rows.Length>7?1f:1.10f)/Mathf.Max(1,rows.Length-1);
            for(int i=0;i<rows.Length;i++){
                var row=elementPage.eleIconDict[rows[i]]?.transform.parent;
                if(row!=null && row.parent==elementPage.eleTrans)row.localPosition=first+step*i;
            }
        }

        private static void RecolorHierarchyImages(GameObject root, bool selectedTone, bool addClockStamp)
        {
            if (root == null) return;
            foreach (Image img in root.GetComponentsInChildren<Image>(true))
            {
                if (img == null) continue;
                if (img.sprite != null)
                    img.sprite = RecolorToChronoSprite(img.sprite, selectedTone, addClockStamp && img.gameObject == root);
                img.color = Color.white;
            }
        }

        private static Sprite RecolorToChronoSprite(Sprite source, bool selectedTone, bool wipeInnerWatermark)
        {
            if (source == null || source.texture == null)
                return source;
            string key = source.GetInstanceID() + (selectedTone ? ":sel:" : ":dim:") + (wipeInnerWatermark ? "1" : "0");
            Sprite cached;
            if (RecoloredCache.TryGetValue(key, out cached) && cached != null)
                return cached;

            Texture2D srcTex = source.texture;
            Rect tr = source.textureRect;
            Rect sr = source.rect;
            int rx = Mathf.Clamp(Mathf.RoundToInt(tr.x), 0, srcTex.width - 1);
            int ry = Mathf.Clamp(Mathf.RoundToInt(tr.y), 0, srcTex.height - 1);
            int rw = Mathf.Clamp(Mathf.RoundToInt(tr.width), 1, srcTex.width - rx);
            int rh = Mathf.Clamp(Mathf.RoundToInt(tr.height), 1, srcTex.height - ry);
            int sw = Mathf.Max(rw, Mathf.RoundToInt(sr.width));
            int sh = Mathf.Max(rh, Mathf.RoundToInt(sr.height));
            int ox = Mathf.Clamp(Mathf.RoundToInt(source.textureRectOffset.x), 0, sw - rw);
            int oy = Mathf.Clamp(Mathf.RoundToInt(source.textureRectOffset.y), 0, sh - rh);

            RenderTexture rt = RenderTexture.GetTemporary(srcTex.width, srcTex.height, 0, RenderTextureFormat.ARGB32);
            RenderTexture prev = RenderTexture.active;
            Color[] subPixels;
            try
            {
                Graphics.Blit(srcTex, rt);
                RenderTexture.active = rt;
                var readableFull = new Texture2D(srcTex.width, srcTex.height, TextureFormat.RGBA32, false);
                readableFull.ReadPixels(new Rect(0, 0, srcTex.width, srcTex.height), 0, 0);
                readableFull.Apply(false, false);
                subPixels = readableFull.GetPixels(rx, ry, rw, rh);
                Object.Destroy(readableFull);
            }
            finally
            {
                RenderTexture.active = prev;
                RenderTexture.ReleaseTemporary(rt);
            }

            var outPixels = new Color[sw * sh];
            Color deepRibbon = selectedTone ? new Color(0.46f, 0.25f, 0.86f, 1f) : new Color(0.34f, 0.18f, 0.68f, 1f);
            Color midRibbon = selectedTone ? new Color(0.62f, 0.39f, 0.98f, 1f) : new Color(0.48f, 0.28f, 0.84f, 1f);
            Color goldTrim = selectedTone ? new Color(1.00f, 0.88f, 0.48f, 1f) : new Color(0.90f, 0.72f, 0.36f, 1f);

            for (int y = 0; y < rh; y++)
            {
                for (int x = 0; x < rw; x++)
                {
                    Color c = subPixels[y * rw + x];
                    if (c.a <= 0.01f) continue;

                    Color.RGBToHSV(c, out float h, out float s, out float v);
                    float outAlpha = c.a > 0.15f ? 1f : c.a;
                    Color mapped;
                    bool nearCenter = wipeInnerWatermark
                        && x > rw * 0.22f && x < rw * 0.78f
                        && y > rh * 0.20f && y < rh * 0.80f;

                    if (nearCenter && v > 0.62f && s < 0.45f)
                    {
                        // Flatten baked water-drop glyph inside the ribbon so TimeTabCrest sits cleanly on solid cloth.
                        mapped = midRibbon;
                    }
                    else if (v < 0.18f)
                    {
                        mapped = new Color(0.14f, 0.07f, 0.24f, outAlpha);
                    }
                    else if (v > 0.80f)
                    {
                        mapped = Color.Lerp(midRibbon, goldTrim, Mathf.Clamp01((v - 0.76f) * 3.8f));
                    }
                    else if (s > 0.10f)
                    {
                        float t = Mathf.Clamp01((v - 0.2f) / 0.6f);
                        mapped = Color.Lerp(deepRibbon, midRibbon, t);
                    }
                    else
                    {
                        mapped = Color.Lerp(c, midRibbon, 0.45f);
                    }
                    mapped.a = outAlpha;
                    outPixels[(oy + y) * sw + (ox + x)] = mapped;
                }
            }

            var outTex = new Texture2D(sw, sh, TextureFormat.RGBA32, false);
            outTex.filterMode = FilterMode.Point;
            outTex.wrapMode = TextureWrapMode.Clamp;
            outTex.SetPixels(outPixels);
            outTex.Apply(false, true);

            Vector2 pivot = new Vector2(sw > 0 ? source.pivot.x / sw : 0.5f, sh > 0 ? source.pivot.y / sh : 0.5f);
            Sprite result = Sprite.Create(outTex, new Rect(0, 0, sw, sh), pivot, source.pixelsPerUnit, 0, SpriteMeshType.FullRect, source.border);
            RecoloredCache[key] = result;
            return result;
        }

        [HarmonyPatch(typeof(SpellBookUI), nameof(SpellBookUI.Activate))]
        private static class InjectTimeBookmarkOnActivatePatch
        {
            private static void Prefix(SpellBookUI __instance) => EnsureSpellBookBookmark(__instance);
        }

        [HarmonyPatch(typeof(SpellBookUI), "LoadSpellPage")]
        private static class FixTimeSpellPageGuidesPatch
        {
            private static void Postfix(SpellBookUI __instance, bool overdriveMode)
            {
                if (!Registered || overdriveMode || __instance == null || __instance.currentElement != Element)
                    return;
                object sbRef = SbRefField?.GetValue(__instance);
                var moreRight = SbMoreRightField?.GetValue(sbRef) as GameObject;
                var spellDict = SbEleSpellDictField?.GetValue(__instance) as Dictionary<ElementType, List<Player.SkillState>>;
                int curPage = SbCurPageIdxField != null ? (int)SbCurPageIdxField.GetValue(__instance) : 0;
                if (moreRight != null && spellDict != null && spellDict.TryGetValue(Element, out List<Player.SkillState> list))
                {
                    int maxPage = Mathf.Max(0, (list.Count - 1) / SBSpellPageUI.MaxSpellCount);
                    if (curPage >= maxPage)
                        moreRight.SetActive(false);
                }
            }
        }

        [HarmonyPatch(typeof(SBElementPageUI), nameof(SBElementPageUI.SetElementEntries))]
        private static class LocalizeTimeElementRowPatch
        {
            private static void Postfix(SBElementPageUI __instance)
            {
                if (!Registered || __instance == null || __instance.eleTextDict == null)
                    return;
                if (__instance.eleTextDict.TryGetValue(Element, out Text txt) && txt != null)
                    txt.text = TextManager.currentLanguage == ChaosLang.Chinese ? ElementName : "Time";
            }
        }

        [HarmonyPatch(typeof(SBElementPageUI), nameof(SBElementPageUI.HandleElementSelection))]
        private static class ElementDirectoryNavigationPatch
        {
            private static bool Prefix(SBElementPageUI __instance, ChaosInputDevice inputDev)
            {
                if (!Registered || __instance == null || __instance.eleIconDict == null || !__instance.eleIconDict.ContainsKey(Element))
                    return true;
                if(inputDev==null)return false;
                InputDirection dir = Globals.GetInputDirection(inputDev.GetMoveVector());
                if (PreHandleSelMethod != null && !(bool)PreHandleSelMethod.Invoke(__instance, new object[] { dir }))
                    return false;

                var elements=ElementOrder(__instance.eleIconDict);
                int idx = Array.IndexOf(elements, __instance.currentElement);
                if (idx < 0) idx = Mathf.Clamp(__instance.currentElementIndex, 0, elements.Length - 1);

                bool moved = false;
                if (dir == InputDirection.Up)
                {
                    moved = true;
                    idx = (idx + elements.Length - 1) % elements.Length;
                }
                else if (dir == InputDirection.Down)
                {
                    moved = true;
                    idx = (idx + 1) % elements.Length;
                }

                if (moved)
                {
                    __instance.currentElementIndex = idx;
                    __instance.currentElement = elements[idx];
                    if (__instance.spellBookUI != null)
                        __instance.spellBookUI.currentElement = __instance.currentElement;
                    __instance.SetElementEntries();
                    PostHandleSelMethod?.Invoke(__instance, null);
                }
                return false;
            }
        }
    }

    internal static class TimeWardrobe
    {
        internal const string Id = "PersonalChronicleRobe";
        internal const string EchoRobe = "PersonalEchoWeaverRobe";
        internal const string NameZh = "时间法袍";
        internal const string NameEn = "Chronicle Robe";
        private const string DescZh = "时间奥术冷却缩短15%，时停延长0.5秒。裁缝升级后冷却缩短20%，时停延长1秒。";
        private const string DescEn = "Reduce Time arcana cooldowns by 15% and extend time stops by 0.5s. Tailoring improves these bonuses to 20% and 1s.";

        internal static bool Wearing(Player p) => p != null && p.outfitID == Id;
        internal static float TimeStopBonus(Player p) => Wearing(p) ? (p.outfitEnhanced ? 1f : .5f) : 0f;
        internal static float CooldownFactor(Player p) => (Wearing(p) ? (p.outfitEnhanced ? .80f : .85f) : 1f) * (TimeMedal.Has(p)?.75f:1f);
        // LegendAPI reads OutfitCatalog directly for modded outfits, bypassing vanilla localization.
        internal static void SyncNames()
        {
            var catalog = Outfits.OutfitCatalog;
            if (catalog == null) return;
            bool zh = TextManager.currentLanguage == ChaosLang.Chinese;
            if (catalog.TryGetValue(SpiritCourt.Id, out var sprites))
                sprites.name = zh ? "元素领主袍" : "Elemental Sovereign";
            if (catalog.TryGetValue(EchoRobe, out var echo))
                echo.name = zh ? "织影法袍" : "Echo Weaver";
            if (catalog.TryGetValue(BloodRobe.Id, out var blood))
                blood.name = zh ? BloodRobe.NameZh : BloodRobe.NameEn;
            if (catalog.TryGetValue(Id, out var time))
                time.name = zh ? NameZh : NameEn;
        }

        internal static void Register()
        {
            Outfits.Register(new OutfitInfo {
                name="Elemental Sovereign",outfit=new Outfit(SpiritCourt.Id,12,new List<OutfitModStat>{new OutfitModStat(Outfits.CustomModType)},true),
                customDesc=(extra,m)=>TextManager.currentLanguage==ChaosLang.Chinese
                    ? "裁缝可反复升级。每次召来两只精灵，轮流掌握混沌、时间及五种元素，持续至本局结束。"
                    : "Tailor repeatedly. Each upgrade summons two more sprites for this run, cycling through Chaos, Time and the five elements."
            });
            Outfits.Register(new OutfitInfo {
                name="Echo Weaver",outfit=new Outfit(EchoRobe,16,new List<OutfitModStat>{new OutfitModStat(Outfits.CustomModType)},true),
                customDesc=(extra,m)=>TextManager.currentLanguage==ChaosLang.Chinese
                    ? "镜像、时序回放和 D4C 分身的伤害提升20%。裁缝升级后提升35%。"
                    : "Echoes from Worlds Apart, Fourth Dimension and D4C deal 20% more damage, or 35% after tailoring."
            });
            var mod = new OutfitModStat(Outfits.CustomModType);
            Outfits.Register(new OutfitInfo
            {
                name = NameEn,
                outfit = new Outfit(Id, 23, new List<OutfitModStat> { mod }, true),
                customDesc = (extra, m) => TextManager.currentLanguage == ChaosLang.Chinese ? DescZh : DescEn
            });
        }
    }

    [HarmonyPatch(typeof(TextManager), nameof(TextManager.GetUIText))]
    internal static class LocalizeTimeElementUITextPatch
    {
        private static void Postfix(string givenID, ref string __result)
        {
            if (string.IsNullOrEmpty(givenID)) return;
            if (givenID == TimeBook.ElementName
                || givenID == "element-" + TimeBook.ElementName
                || givenID == "element-time")
            {
                __result = TextManager.currentLanguage == ChaosLang.Chinese ? "时间" : "Time";
            }
        }
    }

    [HarmonyPatch(typeof(CooldownManager), nameof(CooldownManager.StartCooldownTimer))]
    internal static class TimeRobeCooldown
    {
        internal static float Factor(Player.SkillState skill){
            float robe=TimeBook.IsTimeSkill(skill.skillID)?TimeWardrobe.CooldownFactor(skill.parent):1;
            return ElderContrast.Hostile(skill.parent)?robe*(.73f/1.2f):robe;
        }
        private static void Prefix(CooldownManager __instance, string cooldownID, ref float cooldownOverride)
        {
            Cooldown cd;
            if (!__instance.cooldowns.TryGetValue(cooldownID, out cd) || cd.skillState == null)return;
            float factor=Factor(cd.skillState);
            if(factor==1)return;
            if(cd.isChargeSkill && cooldownOverride<=0)return; // MaxTime already applies the modifier.
            cooldownOverride = factor * (cooldownOverride > 0f ? cooldownOverride : cd.MaxTime);
        }
    }

    [HarmonyPatch(typeof(Cooldown), nameof(Cooldown.MaxTime), MethodType.Getter)]
    internal static class TimeRobeChargeCooldown
    {
        private static void Postfix(Cooldown __instance, ref float __result)
        {
            if (__instance != null && __instance.isChargeSkill && __instance.skillState != null)
            {
                __result *= TimeRobeCooldown.Factor(__instance.skillState);
            }
        }
    }
}
