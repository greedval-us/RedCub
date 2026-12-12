using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
namespace RedCub.Presentation
{
    // Visual feedback only; the Button remains responsible for clicks and drag cancellation.
    public sealed class ButtonPressFeedback:MonoBehaviour,IPointerDownHandler,IPointerUpHandler,IPointerExitHandler
    {
        private RectTransform rect;private Button button;private bool pressed,reduced;
        public void Initialize(bool reducedMotion)
        {
            rect=(RectTransform)transform;button=GetComponent<Button>();reduced=reducedMotion;
            var delta=new Vector2(.5f,.5f)-rect.pivot;
            rect.anchoredPosition+=Vector2.Scale(delta,rect.sizeDelta);rect.pivot=new Vector2(.5f,.5f);
        }
        public void OnPointerDown(PointerEventData e){if(e.button==PointerEventData.InputButton.Left&&button!=null&&button.IsInteractable())pressed=true;}
        public void OnPointerUp(PointerEventData e){pressed=false;}
        public void OnPointerExit(PointerEventData e){pressed=false;}
        private void Update(){if(rect!=null){float target=pressed&&!reduced?.96f:1;float s=Mathf.MoveTowards(rect.localScale.x,target,Time.unscaledDeltaTime*.8f);rect.localScale=new Vector3(s,s,1);}}
        private void OnDisable(){pressed=false;if(rect!=null)rect.localScale=Vector3.one;}
    }
}
