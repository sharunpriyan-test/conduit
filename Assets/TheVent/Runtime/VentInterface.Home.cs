using UnityEngine;

namespace HolidayMaintenance
{
    public sealed partial class VentGame
    {
        private enum HomeItem { Episodes, Options, Credits, Quit, Vents, NewRun, EndingLog, Back, Nightmare }

        private static readonly (HomeItem Item, string Label)[] HomeItems =
        {
            (HomeItem.Episodes, "Episodes"), (HomeItem.Options, "Options"),
            (HomeItem.Credits, "Credits"), (HomeItem.Quit, "Quit"),
        };

        private static readonly (HomeItem Item, string Label)[] EpisodeItems = { (HomeItem.Vents, "1. vents"), (HomeItem.Back, "Back") };

        private static readonly (HomeItem Item, string Label)[] VentsItems =
        {
            (HomeItem.NewRun, "New run"), (HomeItem.EndingLog, "Ending log"), (HomeItem.Back, "Back"),
        };

        private static readonly (HomeItem Item, string Label)[] NightmareItems =
        {
            (HomeItem.NewRun, "New run"), (HomeItem.Nightmare, "Nightmare"),
            (HomeItem.EndingLog, "Ending log"), (HomeItem.Back, "Back"),
        };

        private static readonly Color QuitTint = new Color32(194, 151, 150, 255);
        private HomeItem homeSelection, listSelection = HomeItem.Vents;
        private HomeItem episodeSelection = HomeItem.NewRun;
        private bool homePointerKnown, homeArtAttempted;
        private RenderTexture homeStill;

        private (HomeItem Item, string Label)[] MenuItems => view switch
        {
            View.Episodes => EpisodeItems,
            View.Episode => EndingCount == RunStory.Endings.Length ? NightmareItems : VentsItems,
            _ => HomeItems,
        };

        private HomeItem MenuSelection
        {
            get => view switch
            {
                View.Episodes => listSelection,
                View.Episode => episodeSelection,
                _ => homeSelection,
            };
            set
            {
                if (view == View.Episode) episodeSelection = value;
                else if (view == View.Episodes) listSelection = value;
                else if (view == View.Menu) homeSelection = value;
            }
        }

        private void UpdateHomeInput()
        {
            if (Input.GetKeyDown(KeyCode.Escape))
            {
                ClickTone(true);
                if (view == View.Menu) homeSelection = HomeItem.Quit;
                else OpenHomeItem(HomeItem.Back);
                return;
            }
            bool up = Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W);
            bool down = Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S);
            if (up != down)
            {
                MoveHomeSelection(up ? -1 : 1);
                ClickTone(false);
            }
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
            {
                ClickTone(true);
                OpenHomeItem(MenuSelection);
            }
        }

        private void MoveHomeSelection(int direction)
        {
            var items = MenuItems;
            int count = items.Length;
            int next = System.Array.FindIndex(items, entry => entry.Item == MenuSelection);
            MenuSelection = items[(next + direction + count) % count].Item;
        }

        private void OpenHomeItem(HomeItem item)
        {
            switch (item)
            {
                case HomeItem.Episodes: listSelection = HomeItem.Vents; cursor(View.Episodes); break;
                case HomeItem.Vents:
                    episodeSelection = HomeItem.NewRun;
                    cursor(View.Episode);
                    break;
                case HomeItem.Options: OpenSettings(); break;
                case HomeItem.Credits: OpenLicenses(); break;
                case HomeItem.Quit: Application.Quit(); break;
                case HomeItem.NewRun: nightmare = false; Begin(false); break;
                case HomeItem.Nightmare:
                    if (EndingCount == RunStory.Endings.Length) { nightmare = true; Begin(false); }
                    break;
                case HomeItem.EndingLog: Open(View.Archive); break;
                case HomeItem.Back:
                    listSelection = HomeItem.Vents;
                    cursor(view == View.Episode ? View.Episodes : View.Menu);
                    break;
            }
        }

        private static Rect HomeRow(int index) =>
            R(140, 458 + index * 76 + (HomeItems[index].Item == HomeItem.Quit ? 44 : 0), 360, 66);

        private void Menu()
        {
            HomeBackdrop();
            Photo(R(88, 118, 752, 326), "HeadingHome");

            // Resolve the selection before drawing. A stationary pointer must not
            // override the keyboard selection or switch rows on returning home.
            if (Paint)
            {
                if (homePointerKnown && uiMove)
                {
                    for (int i = 0; i < HomeItems.Length; i++)
                        if (Hover(HomeRow(i))) homeSelection = HomeItems[i].Item;
                }
                homePointerKnown = true;
            }

            for (int i = 0; i < HomeItems.Length; i++)
            {
                var (item, caption) = HomeItems[i];
                Rect row = HomeRow(i);
                bool selected = item == homeSelection;
                bool quit = item == HomeItem.Quit;
                Print(row, caption, quit ? 32 : 38, selected ? Color.white : quit ? QuitTint : Ash,
                    selected ? Letter.Strong : Letter.Body, glow: selected);
                if (!Hit(row)) continue;
                homeSelection = item;
                OpenHomeItem(item);
                return;
            }

            Print(R(1520, 964, 274, 50), "v" + Application.version, 21, Ash,
                Letter.Code, TextAnchor.MiddleRight);
        }

        private void HomeBackdrop()
        {
            if (!Paint) return;
            if (homeStill != null && homeStill.IsCreated())
                GUI.DrawTexture(R(0, 0, 1920, 1080), homeStill, ScaleMode.StretchToFill, false);
            else
                Plate(16);
        }

        private void PrepareHomeArt()
        {
            // Prepare the background outside IMGUI so the render uses the same
            // linear-to-sRGB conversion as the pause frame, including on restore.
            if (homeArtAttempted && (homeStill == null || homeStill.IsCreated())) return;
            ReleaseHomeArt();
            homeArtAttempted = true;
            if (!SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.ARGB32)) return;
            Shader shader = Resources.Load<Shader>("Vent/Paused");
            if (shader == null || !shader.isSupported) return;
            homeStill = new RenderTexture(1600, 900, 0, RenderTextureFormat.ARGB32)
            {
                name = "Main menu junction still", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp,
            };
            if (!homeStill.Create())
            {
                ReleaseHomeArt();
                return;
            }
            Vector3 junction = layout[Point.Junction].Position;
            var rig = new GameObject("Main menu still camera");
            Camera shot = rig.AddComponent<Camera>();
            shot.enabled = false;
            // Render the junction and apply the same steel grade as the pause
            // screen just once. Only the finished image remains resident.
            var frame = RenderTexture.GetTemporary(homeStill.width, homeStill.height, 24, RenderTextureFormat.ARGB32);
            var grade = new Material(shader);
            grade.SetFloat("_Home", 1);
            shot.targetTexture = frame;
            shot.clearFlags = CameraClearFlags.SolidColor;
            shot.backgroundColor = new Color(.008f, .013f, .024f);
            shot.nearClipPlane = .028f;
            shot.farClipPlane = 27;
            shot.fieldOfView = 53;
            shot.allowHDR = false;
            rig.transform.SetPositionAndRotation(junction + new Vector3(-.28f, .35f, -3.35f), Quaternion.Euler(-4, -12, -3));
            AddHomeLight(rig.transform, junction + new Vector3(-.52f, .81f, -2.55f), new Color(.37f, .57f, .95f), .92f, 4.25f);
            AddHomeLight(rig.transform, junction + new Vector3(.41f, .47f, .52f), new Color(1, .17f, .11f), 1.2f, 2.6f);
            AddHomeLight(rig.transform, junction + new Vector3(-.26f, .83f, 3.2f), new Color(.25f, .52f, .9f), .44f, 4.6f);
            Color ambient = RenderSettings.ambientLight;
            RenderTexture previous = RenderTexture.active;
            bool previousWrite = GL.sRGBWrite;
            try
            {
                RenderSettings.ambientLight = new Color(.055f, .068f, .091f);
                shot.Render();
                GL.sRGBWrite = homeStill.sRGB;
                Graphics.Blit(frame, homeStill, grade);
            }
            finally
            {
                RenderSettings.ambientLight = ambient;
                RenderTexture.active = previous;
                GL.sRGBWrite = previousWrite;
                shot.targetTexture = null;
                RenderTexture.ReleaseTemporary(frame);
                Destroy(grade);
                rig.SetActive(false);
                Destroy(rig);
            }
        }

        private static void AddHomeLight(Transform owner, Vector3 at, Color color, float intensity, float range)
        {
            Light lamp = new GameObject("Still lighting").AddComponent<Light>();
            lamp.transform.SetParent(owner, false);
            lamp.transform.position = at;
            lamp.type = LightType.Point;
            lamp.renderMode = LightRenderMode.ForcePixel;
            lamp.color = color;
            lamp.intensity = intensity;
            lamp.range = range;
        }

        private void ReleaseHomeArt()
        {
            if (homeStill != null)
            {
                homeStill.Release();
                Destroy(homeStill);
                homeStill = null;
            }
        }
    }
}
