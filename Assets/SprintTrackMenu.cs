using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public sealed class SprintTrackMenu : MonoBehaviour
{
    public const string MenuScene = "TrackSelect";
    [SerializeField] private Texture2D orbitalPreview;
    [SerializeField] private Texture2D cloudPreview;
    [SerializeField] private Texture2D forestPreview;
    [SerializeField] private Texture2D abyssalPreview;
    [SerializeField] private SprintCarDefinition[] garage;
    [SerializeField] private Camera previewCamera;
    [SerializeField] private Transform previewAnchor;
    private RenderTexture carPreview;
    private GameObject displayCar;
    private int selectedCar;
    private GUIStyle title, heading, cardHeading, copy, badge;
    private bool loading;

    private void Awake()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Time.timeScale = 1;
        if (garage != null && garage.Length > 0 && previewCamera && previewAnchor)
        {
            selectedCar = SprintCarDefinition.SelectedIndex(garage.Length);
            carPreview = new RenderTexture(560, 312, 24);
            previewCamera.targetTexture = carPreview;
            ShowCar();
        }
    }

    private void Update()
    {
        if(displayCar) displayCar.transform.Rotate(0, Time.unscaledDeltaTime * 12f, 0);
        var keys = Keyboard.current;
        if (keys == null) return;
        if (keys.qKey.wasPressedThisFrame) ShiftCar(-1);
        if (keys.eKey.wasPressedThisFrame) ShiftCar(1);
        if (keys.digit1Key.wasPressedThisFrame) Open("CoastlineSprint");
        if (keys.digit2Key.wasPressedThisFrame) Open("Cloudspire");
        if (keys.digit3Key.wasPressedThisFrame) Open("MoonfallForest");
        if (keys.digit4Key.wasPressedThisFrame) Open("AbyssalPassage");
    }

    private void Open(string scene)
    {
        if (loading) return;
        loading = true;
        SceneManager.LoadSceneAsync(scene);
    }

    private void OnGUI()
    {
        if (title == null)
        {
            title = Label(49, Color.white, true);
            heading = Label(23, Color.white, true);
            cardHeading = Label(20, Color.white, true);
            cardHeading.wordWrap = false;
            copy = Label(15, new Color(.77f,.84f,.92f), false);
            badge = Label(16, new Color(.47f,.91f,.91f), true);
        }
        Fill(new Rect(0,0,Screen.width,Screen.height), new Color(.024f,.041f,.072f));
        float scale = Mathf.Min(Screen.width/1040f,Screen.height/700f);
        var old = GUI.matrix;
        GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width-1040*scale)*.5f,(Screen.height-700*scale)*.5f,0),
            Quaternion.identity, new Vector3(scale,scale,1));
        GUI.Label(new Rect(44,37,940,70),"COASTLINE SPRINT",title);
        GUI.Label(new Rect(48,106,940,31),loading ? "LOADING TRACK" : "CHOOSE A CIRCUIT",badge);
        Card(new Rect(48,142,226,320),orbitalPreview,"Orbital Coast","1","10.00 km beneath the rings","CoastlineSprint");
        Card(new Rect(287,142,226,320),cloudPreview,"Cloudspire Viaduct","2","Above the mountain clouds","Cloudspire");
        Card(new Rect(526,142,226,320),forestPreview,"Moonfall Forest","3","Through moonlit pines","MoonfallForest");
        Card(new Rect(766,142,226,320),abyssalPreview,"Abyssal Passage","4","A glass tunnel under the sea","AbyssalPassage");
        GaragePanel();
        GUI.Label(new Rect(48,650,930,32),"Click a circuit or press 1–4     ·     F1 returns here from any race",copy);
        GUI.matrix = old;
    }

    private void ShiftCar(int step)
    {
        if (loading || garage == null || garage.Length == 0) return;
        selectedCar = (selectedCar + step + garage.Length) % garage.Length;
        SprintCarDefinition.Select(selectedCar);
        ShowCar();
    }

    private void ShowCar()
    {
        if (displayCar)
        {
            displayCar.SetActive(false);
            Destroy(displayCar);
        }
        displayCar = Instantiate(garage[selectedCar].model, previewAnchor, false);
    }

    private void OnDestroy()
    {
        if (!carPreview) return;
        if (previewCamera) previewCamera.targetTexture = null;
        carPreview.Release();
        Destroy(carPreview);
    }

    private void GaragePanel()
    {
        if (garage == null || garage.Length == 0) return;
        var car = garage[selectedCar];
        Fill(new Rect(48,478,944,152), new Color(.08f,.14f,.21f));
        var photo = new Rect(730,482,258,144);
        if (carPreview) GUI.DrawTexture(photo,carPreview,ScaleMode.ScaleToFit);
        GUI.Label(new Rect(61,485,520,27),"GARAGE  /  Q · E",badge);
        GUI.Label(new Rect(113,511,580,35),car.displayName,heading);
        GUI.Label(new Rect(113,550,596,28),car.character,copy);
        GUI.Label(new Rect(113,582,598,29),$"{car.topSpeedKph:0} km/h target   ·   {car.mass:0} kg   ·   {selectedCar+1}/{garage.Length}",badge);
        if (GUI.Button(new Rect(64,520,36,77),"<")) ShiftCar(-1);
        if (GUI.Button(new Rect(682,520,36,77),">")) ShiftCar(1);
    }


    private void Card(Rect rectangle,Texture preview,string label,string key,string detail,string scene)
    {
        bool hovering = rectangle.Contains(Event.current.mousePosition);
        Fill(rectangle,hovering ? new Color(.16f,.36f,.42f) : new Color(.08f,.14f,.21f));
        var photo = new Rect(rectangle.x+3,rectangle.y+3,rectangle.width-6,218);
        if(preview) GUI.DrawTexture(photo,preview,ScaleMode.ScaleAndCrop);
        GUI.Label(new Rect(rectangle.x+10,rectangle.y+238,rectangle.width-17,41),label,cardHeading);
        GUI.Label(new Rect(rectangle.x+10,rectangle.y+280,rectangle.width-17,28),detail,copy);
        var shortcut = new Rect(photo.x+8,photo.y+8,27,27);
        Fill(shortcut,new Color(.024f,.041f,.072f,.92f));
        GUI.Label(new Rect(shortcut.x+7,shortcut.y+1,22,25),key,badge);
        if(GUI.Button(rectangle,GUIContent.none,GUIStyle.none)) Open(scene);
    }

    private static GUIStyle Label(int size,Color color,bool bold)
    {
        var style=new GUIStyle(GUI.skin.label){fontSize=size,fontStyle=bold?FontStyle.Bold:FontStyle.Normal};
        style.normal.textColor=color;
        return style;
    }

    private static void Fill(Rect rect,Color color)
    {
        var old=GUI.color;
        GUI.color=color;
        GUI.DrawTexture(rect,Texture2D.whiteTexture);
        GUI.color=old;
    }
}



